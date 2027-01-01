using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RSipe.App.Hosting;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Accounts;
using RSipe.Lib.Mail;
using RSipe.Lib.Text;

namespace RSipe.App.Login;

/// <summary>
/// Sign-in with a mailed code. Every request for a code stores one, for any address, and only a
/// member, an open invite or the admin setting gets the mail. So the answers, and their timing, don't
/// depend on who the address is, except in two cases: a failed mail to a member is reported (see
/// <see cref="FailedCodeMails"/>), and only mailed codes count toward the day's mails, so a used-up
/// mail limit can show that an address is a member.
/// </summary>
public sealed class SignInOrchestrator(
    RSipeDbContext database,
    TimeProvider clock,
    IOptions<LoginOptions> options,
    Sessions sessions,
    RequestLimits limits,
    MailBudget budget,
    BackgroundWork background,
    FailedCodeMails failedMails,
    IMailSender mail,
    ILogger<SignInOrchestrator> logger)
{
    public const int CodesPerDay = 5;
    public const int CodeRequestsPerDay = 6;
    public const int SignInTriesPerHour = 30;

    private static readonly TimeSpan Hour = TimeSpan.FromHours(1);
    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    // One process writes the database, so a lock in memory makes count-then-add safe.
    private static readonly SemaphoreSlim CodeLock = new(1, 1);

    /// <summary>
    /// Asks for a code. The checks run in this order: the client address's daily limit, the app's
    /// mails of the day, then the address's limits. The mail check follows only from the mail count and
    /// the address's own requests (<see cref="MailBudget.CodeLimit"/>), which a stranger has too. The
    /// mail count rises only for mailed codes, so a used-up limit can show that an address is a member.
    /// Then it stores a code and queues its mail, and the address is only looked up in the background,
    /// after the answer. <paramref name="failedRequestId"/> names an earlier request whose mail failed:
    /// see <see cref="AddCodeAsync"/>.
    /// </summary>
    public async Task<CodeRequestOutcome> RequestCodeAsync(
        string normalizedEmail, MailLanguage language, string? failedRequestId, string clientKey, CancellationToken cancellationToken)
    {
        if (limits.TryCount($"code:{clientKey}", CodeRequestsPerDay, Day) is { } clientWait)
            return Refused(clientWait, $"the client address asked for {CodeRequestsPerDay} codes in the last 24 hours");

        var emailHash = Secrets.EmailHash(normalizedEmail);
        var since = clock.GetUtcNow().UtcDateTime - Day;
        var earlier = await database.SignInCodes.CountAsync(row => row.EmailHash == emailHash && row.CreatedAt > since, cancellationToken);
        var limit = MailBudget.CodeLimit(earlier);
        if (await budget.WaitAsync(database, limit, cancellationToken) is { } budgetWait)
            return Refused(budgetWait, $"{limit} of the day's mails are used up, the limit for this address's codes");

        var failedCodeId = failedRequestId is null ? null : failedMails.FailedCodeId(failedRequestId);
        var (codeId, code, addressWait) = await AddCodeAsync(normalizedEmail, failedCodeId, cancellationToken);
        if (addressWait is { } wait)
            return Refused(wait, $"the address asked for a code less than {SignInRules.CodeInterval.TotalMinutes} minute ago, or {CodesPerDay} times in 24 hours");

        var requestId = RandomName.New();
        background.Enqueue((services, stoppingToken) =>
            services.GetRequiredService<SignInOrchestrator>().MailCodeAsync(codeId, requestId, normalizedEmail, code, language, stoppingToken));
        logger.LogInformation("Sign-in code {CodeId} asked", codeId);
        return CodeRequestOutcome.Accepted(requestId);
    }

    /// <summary>
    /// Mails the code when the address is a member, an open invite or the admin setting, and the
    /// day's mails are not used up. Runs in the background, after the answer. A mail that fails
    /// after its retry is marked failed under <paramref name="requestId"/>, for the page to ask about.
    /// A mail dropped because the day's mails are used up is not marked (see the check below).
    /// </summary>
    public async Task MailCodeAsync(int codeId, string requestId, string normalizedEmail, string code, MailLanguage language, CancellationToken cancellationToken)
    {
        if (await FindRecipientAsync(normalizedEmail, cancellationToken) is not { } recipient)
        {
            logger.LogInformation("Sign-in code {CodeId}: the address is no member, open invite or admin, so no mail", codeId);
            return;
        }

        // The same limit as at the request: the codes of this address from before this one.
        var emailHash = Secrets.EmailHash(normalizedEmail);
        var since = clock.GetUtcNow().UtcDateTime - Day;
        var earlier = await database.SignInCodes.CountAsync(row => row.EmailHash == emailHash && row.CreatedAt > since && row.Id < codeId, cancellationToken);
        var limit = MailBudget.CodeLimit(earlier);
        if (!await budget.TryTakeAsync(database, SentMailKind.SignInCode, limit, cancellationToken))
        {
            // Not marked failed: a burst of requests passes the check at request time, so anyone could
            // use up the budget on purpose and read from the marks which addresses are members.
            logger.LogWarning("Sign-in code {CodeId}: not mailed, {MailsPerDay} of the day's mails are used up", codeId, limit);
            return;
        }

        try
        {
            await mail.SendAsync(LoginMails.Code(language, normalizedEmail, recipient.Name, code), cancellationToken);
            logger.LogInformation("Sign-in code {CodeId} mailed to {Recipient}", codeId, recipient.Kind);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Sign-in code {CodeId}: the mail failed", codeId);
            failedMails.MarkFailed(requestId, codeId);
        }
    }

    /// <summary>
    /// Signs in with the newest code of the address. Each call uses up one of its tries before the
    /// compare, in one statement, so calls at the same time can't try more codes than
    /// <see cref="SignInRules.MaxTries"/>. A right code starts a session.
    /// </summary>
    public async Task<VerifyOutcome> VerifyAsync(
        string normalizedEmail, string code, MailLanguage language, string clientKey, CancellationToken cancellationToken)
    {
        if (limits.TryCount($"verify:{clientKey}", SignInTriesPerHour, Hour) is { } wait)
        {
            LogRefused(wait, $"the client address tried {SignInTriesPerHour} sign-ins in the last hour");
            return VerifyOutcome.Wait(wait);
        }

        var emailHash = Secrets.EmailHash(normalizedEmail);
        var now = clock.GetUtcNow().UtcDateTime;
        var latest = await database.SignInCodes.AsNoTracking()
            .Where(row => row.EmailHash == emailHash)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .Select(row => new { row.Id, row.CodeHash })
            .FirstOrDefaultAsync(cancellationToken);
        var counted = latest is null ? 0 : await database.SignInCodes
            .Where(row => row.Id == latest.Id && row.UsedAt == null && row.Tries < SignInRules.MaxTries && row.ExpiresAt > now)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.Tries, row => row.Tries + 1), cancellationToken);
        if (latest is null || counted == 0)
        {
            logger.LogInformation("Sign-in refused: no working code (code {CodeId})", latest?.Id);
            return VerifyOutcome.NewCodeNeeded;
        }

        if (!Secrets.SameHash(latest.CodeHash, Secrets.CodeHash(emailHash, code)))
        {
            var tries = await database.SignInCodes.Where(row => row.Id == latest.Id).Select(row => row.Tries).FirstAsync(cancellationToken);
            var left = SignInRules.MaxTries - tries;
            if (left <= 0)
            {
                logger.LogWarning("Sign-in code {CodeId} locked after {MaxTries} tries", latest.Id, SignInRules.MaxTries);
                return VerifyOutcome.NewCodeNeeded;
            }

            logger.LogInformation("Sign-in code {CodeId}: wrong code, {TriesLeft} tries left", latest.Id, left);
            return VerifyOutcome.Wrong(left);
        }

        // Of two calls with the right code, only the first to mark it used signs in.
        var used = await database.SignInCodes
            .Where(row => row.Id == latest.Id && row.UsedAt == null)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.UsedAt, now), cancellationToken);
        if (used == 0)
        {
            logger.LogInformation("Sign-in code {CodeId}: refused, already used", latest.Id);
            return VerifyOutcome.NewCodeNeeded;
        }

        var user = await FindOrAddUserAsync(normalizedEmail, language, now, cancellationToken);
        if (user is null)
        {
            logger.LogWarning("Sign-in code {CodeId}: right code, but the address is no member, open invite or admin", latest.Id);
            return VerifyOutcome.NewCodeNeeded;
        }

        var session = await sessions.StartAsync(user.Id, cancellationToken);
        user.LastActiveAt = now;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("User {UserId} signed in with code {CodeId}, session {SessionId}", user.Id, latest.Id, session.Id);
        var invitations = await database.GroupMembers.CountAsync(row => row.UserId == user.Id && row.AcceptedAt == null, cancellationToken);
        var joinRequests = user.Role == UserRole.Admin ? await database.JoinRequests.CountAsync(cancellationToken) : 0;
        return VerifyOutcome.SignedIn(new Me(user.Id, user.DisplayName, user.Email, user.Role, invitations, joinRequests), session.Token);
    }

    // Adds a new code, which replaces the older one, unless the address asked for one less than a
    // minute ago or CodesPerDay times in the last 24 hours: then it returns how long to wait. The minute
    // does not count when the newest code is failedCodeId, whose mail never arrived. The id is of this
    // address's code only, so it skips nothing for another address; the daily limit stays.
    private async Task<(int CodeId, string Code, TimeSpan? Wait)> AddCodeAsync(string normalizedEmail, int? failedCodeId, CancellationToken cancellationToken)
    {
        var emailHash = Secrets.EmailHash(normalizedEmail);
        await CodeLock.WaitAsync(cancellationToken);
        try
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var recent = await database.SignInCodes
                .Where(code => code.EmailHash == emailHash && code.CreatedAt > now - Day)
                .OrderByDescending(code => code.CreatedAt)
                .ThenByDescending(code => code.Id)
                .Select(code => new { code.Id, code.CreatedAt })
                .Take(CodesPerDay)
                .ToListAsync(cancellationToken);
            if (recent.Count > 0 && recent[0].Id != failedCodeId && recent[0].CreatedAt + SignInRules.CodeInterval > now)
                return (0, "", recent[0].CreatedAt + SignInRules.CodeInterval - now);
            if (recent.Count >= CodesPerDay)
                return (0, "", recent[^1].CreatedAt + Day - now);

            // Codes older than a day count for no limit and work no more.
            await database.SignInCodes.Where(code => code.CreatedAt <= now - Day).ExecuteDeleteAsync(cancellationToken);

            var plain = Secrets.NewCode();
            var row = new SignInCode
            {
                EmailHash = emailHash,
                CodeHash = Secrets.CodeHash(emailHash, plain),
                CreatedAt = now,
                ExpiresAt = now + SignInRules.CodeLifetime,
            };
            database.SignInCodes.Add(row);
            await database.SaveChangesAsync(cancellationToken);
            return (row.Id, plain, null);
        }
        finally
        {
            CodeLock.Release();
        }
    }

    private CodeRequestOutcome Refused(TimeSpan wait, string reason)
    {
        LogRefused(wait, reason);
        return new CodeRequestOutcome(wait);
    }

    private void LogRefused(TimeSpan wait, string reason) =>
        logger.LogWarning("Refused for {Seconds} s: {Reason}", (int)Math.Ceiling(wait.TotalSeconds), reason);

    private async Task<(string Kind, string Name)?> FindRecipientAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        var member = await database.Users
            .Where(user => user.Email == normalizedEmail && user.LeftAt == null)
            .Select(user => new { user.Id, user.DisplayName })
            .FirstOrDefaultAsync(cancellationToken);
        if (member is not null)
            return ($"user {member.Id}", member.DisplayName);

        var invite = await OpenInvite(normalizedEmail, clock.GetUtcNow().UtcDateTime).Select(row => new { row.Id, row.Name }).FirstOrDefaultAsync(cancellationToken);
        if (invite is not null)
            return ($"invite {invite.Id}", invite.Name);

        return options.Value.IsAdmin(normalizedEmail) ? ("the admin setting", AdminName()) : null;
    }

    // A member signs in as themselves; an open invite or the admin setting becomes a new member.
    private async Task<User?> FindOrAddUserAsync(string normalizedEmail, MailLanguage language, DateTime now, CancellationToken cancellationToken)
    {
        var isAdmin = options.Value.IsAdmin(normalizedEmail);
        var member = await database.Users.FirstOrDefaultAsync(user => user.Email == normalizedEmail && user.LeftAt == null, cancellationToken);
        if (member is not null)
        {
            if (isAdmin && member.Role != UserRole.Admin)
            {
                member.Role = UserRole.Admin;
                logger.LogInformation("User {UserId} is admin by the admin setting", member.Id);
            }

            return member;
        }

        var invite = await OpenInvite(normalizedEmail, now).FirstOrDefaultAsync(cancellationToken);
        if (invite is null && !isAdmin)
            return null;

        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var user = new User
        {
            DisplayName = invite?.Name ?? AdminName(),
            Email = normalizedEmail,
            Role = isAdmin ? UserRole.Admin : UserRole.Member,
            MailLanguage = invite?.Language ?? language,
            CreatedAt = now,
        };
        database.Users.Add(user);
        await database.SaveChangesAsync(cancellationToken);
        if (invite is not null)
        {
            invite.UserId = user.Id;
            await database.SaveChangesAsync(cancellationToken);
            logger.LogInformation("User {UserId} joined through invite {InviteId}", user.Id, invite.Id);
        }
        else
        {
            logger.LogInformation("User {UserId} joined as admin by the admin setting", user.Id);
        }

        await transaction.CommitAsync(cancellationToken);
        return user;
    }

    // An invite nobody used yet, and not older than its lifetime.
    private IQueryable<Invite> OpenInvite(string normalizedEmail, DateTime now)
    {
        var oldest = now - InviteRules.Lifetime;
        return database.Invites.Where(invite => invite.Email == normalizedEmail && invite.UserId == null
            && (invite.LastSentAt ?? invite.CreatedAt) > oldest);
    }

    private string AdminName() => string.IsNullOrWhiteSpace(options.Value.AdminName) ? "Admin" : options.Value.AdminName.Trim();
}

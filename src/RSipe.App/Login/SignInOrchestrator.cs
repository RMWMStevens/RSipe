using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Accounts;
using RSipe.Lib.Mail;

namespace RSipe.App.Login;

/// <summary>
/// Sign-in with a mailed code. Every request for a code stores one, for any address, and only a
/// member, an open invite or the admin setting gets the mail. So the answers, and their timing, are
/// the same for every address: nobody learns from them who is a member.
/// </summary>
public sealed class SignInOrchestrator(
    RSipeDbContext database,
    TimeProvider clock,
    IOptions<LoginOptions> options,
    Sessions sessions,
    ILogger<SignInOrchestrator> logger)
{
    public const int CodesPerDay = 5;

    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    // One process writes the database, so a lock in memory makes count-then-add safe.
    private static readonly SemaphoreSlim CodeLock = new(1, 1);

    /// <summary>
    /// Adds a new code for the address, which replaces the older one, unless the address asked for
    /// one less than a minute ago or <see cref="CodesPerDay"/> times in the last 24 hours.
    /// </summary>
    public async Task<NewCode> AddCodeAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        var emailHash = Secrets.EmailHash(normalizedEmail);
        await CodeLock.WaitAsync(cancellationToken);
        try
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var recent = await database.SignInCodes
                .Where(code => code.EmailHash == emailHash && code.CreatedAt > now - Day)
                .OrderByDescending(code => code.CreatedAt)
                .Select(code => code.CreatedAt)
                .Take(CodesPerDay)
                .ToListAsync(cancellationToken);
            if (recent.Count > 0 && recent[0] + SignInRules.CodeInterval > now)
                return NewCode.Wait(recent[0] + SignInRules.CodeInterval - now);
            if (recent.Count >= CodesPerDay)
                return NewCode.Wait(recent[^1] + Day - now);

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
            return NewCode.Added(row.Id, plain);
        }
        finally
        {
            CodeLock.Release();
        }
    }

    /// <summary>
    /// Mails the code when the address is a member, an open invite or the admin setting, and the
    /// day's mails are not used up. Runs in the background, after the answer.
    /// </summary>
    public async Task MailCodeAsync(
        int codeId, string normalizedEmail, string code, MailLanguage language,
        MailBudget budget, IMailSender mail, CancellationToken cancellationToken)
    {
        var recipient = await FindRecipientAsync(normalizedEmail, cancellationToken);
        if (recipient is null)
        {
            logger.LogInformation("Sign-in code {CodeId}: the address is no member, open invite or admin, so no mail", codeId);
            return;
        }

        if (!await budget.TryTakeAsync(database, SentMailKind.SignInCode, cancellationToken))
        {
            logger.LogWarning("Sign-in code {CodeId}: not mailed, the day's {MailsPerDay} mails are used up", codeId, MailBudget.PerDay);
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
        }
    }

    /// <summary>
    /// Signs in with the newest code of the address. A right code starts a session and sets its
    /// cookie; a wrong one counts a try.
    /// </summary>
    public async Task<VerifyOutcome> VerifyAsync(
        string normalizedEmail, string code, MailLanguage language, HttpResponse response, CancellationToken cancellationToken)
    {
        var emailHash = Secrets.EmailHash(normalizedEmail);
        var now = clock.GetUtcNow().UtcDateTime;
        var latest = await database.SignInCodes.AsNoTracking()
            .Where(row => row.EmailHash == emailHash)
            .OrderByDescending(row => row.CreatedAt)
            .ThenByDescending(row => row.Id)
            .FirstOrDefaultAsync(cancellationToken);
        if (latest is null || latest.UsedAt is not null || latest.ExpiresAt <= now || latest.FailedTries >= SignInRules.MaxTries)
        {
            logger.LogInformation("Sign-in refused: no working code (code {CodeId})", latest?.Id);
            return VerifyOutcome.NewCodeNeeded;
        }

        if (!Secrets.SameHash(latest.CodeHash, Secrets.CodeHash(emailHash, code)))
            return await CountWrongTryAsync(latest.Id, cancellationToken);

        // Marks the code used in one statement, so of two calls with the same code only one signs in.
        var used = await database.SignInCodes
            .Where(row => row.Id == latest.Id && row.UsedAt == null && row.FailedTries < SignInRules.MaxTries)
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

        var sessionId = await sessions.StartAsync(user.Id, response, cancellationToken);
        user.LastActiveAt = now;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("User {UserId} signed in with code {CodeId}, session {SessionId}", user.Id, latest.Id, sessionId);
        return VerifyOutcome.SignedIn(new Me(user.Id, user.DisplayName, user.Email, user.Role));
    }

    private async Task<VerifyOutcome> CountWrongTryAsync(int codeId, CancellationToken cancellationToken)
    {
        var counted = await database.SignInCodes
            .Where(row => row.Id == codeId && row.UsedAt == null && row.FailedTries < SignInRules.MaxTries)
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.FailedTries, row => row.FailedTries + 1), cancellationToken);
        var tries = await database.SignInCodes.Where(row => row.Id == codeId).Select(row => row.FailedTries).FirstAsync(cancellationToken);
        var left = SignInRules.MaxTries - tries;
        if (counted == 0 || left <= 0)
        {
            logger.LogWarning("Sign-in code {CodeId} locked after {MaxTries} wrong tries", codeId, SignInRules.MaxTries);
            return VerifyOutcome.NewCodeNeeded;
        }

        logger.LogInformation("Sign-in code {CodeId}: wrong code, {TriesLeft} tries left", codeId, left);
        return VerifyOutcome.Wrong(left);
    }

    private async Task<Recipient?> FindRecipientAsync(string normalizedEmail, CancellationToken cancellationToken)
    {
        var member = await database.Users
            .Where(user => user.Email == normalizedEmail && user.LeftAt == null)
            .Select(user => new { user.Id, user.DisplayName })
            .FirstOrDefaultAsync(cancellationToken);
        if (member is not null)
            return new Recipient($"user {member.Id}", member.DisplayName);

        var invite = await OpenInvite(normalizedEmail).Select(row => new { row.Id, row.Name }).FirstOrDefaultAsync(cancellationToken);
        if (invite is not null)
            return new Recipient($"invite {invite.Id}", invite.Name);

        return options.Value.IsAdmin(normalizedEmail) ? new Recipient("the admin setting", AdminName()) : null;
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

        var invite = await OpenInvite(normalizedEmail).FirstOrDefaultAsync(cancellationToken);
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

    private IQueryable<Invite> OpenInvite(string normalizedEmail) =>
        database.Invites.Where(invite => invite.Email == normalizedEmail && invite.UserId == null && invite.WithdrawnAt == null);

    private string AdminName() => string.IsNullOrWhiteSpace(options.Value.AdminName) ? "Admin" : options.Value.AdminName.Trim();

    private sealed record Recipient(string Kind, string Name);
}

/// <summary>A new code and its row id, or how long the address must wait for one.</summary>
public sealed record NewCode(int CodeId, string Code, TimeSpan? RetryAfter)
{
    public static NewCode Added(int codeId, string code) => new(codeId, code, null);

    public static NewCode Wait(TimeSpan retryAfter) => new(0, "", retryAfter);
}

/// <summary>How a sign-in with a code ended.</summary>
public sealed record VerifyOutcome(Me? Me, SignInFailure? Failure)
{
    public static readonly VerifyOutcome NewCodeNeeded = new(null, new SignInFailure(SignInFailureReason.NewCodeNeeded, 0));

    public static VerifyOutcome Wrong(int triesLeft) => new(null, new SignInFailure(SignInFailureReason.WrongCode, triesLeft));

    public static VerifyOutcome SignedIn(Me me) => new(me, null);
}

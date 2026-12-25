using Microsoft.EntityFrameworkCore;
using RSipe.App.AtHome;
using RSipe.App.Groups;
using RSipe.App.Recipes;
using RSipe.App.Week;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Accounts;
using RSipe.Lib.Mail;
using RSipe.Lib.Offers;
using RSipe.Lib.Week;

namespace RSipe.App.Login;

/// <summary>
/// The signed-in member's account, and the admin's People page: invites, members and the list of requests to join
/// (answering one is <c>JoinRequestOrchestrator</c>).
/// </summary>
public sealed class AccountOrchestrator(
    RSipeDbContext database,
    TimeProvider clock,
    MailBudget budget,
    IMailSender mail,
    ILogger<AccountOrchestrator> logger)
{
    /// <summary>Returns the member, or <see langword="null"/> when the account left.</summary>
    public Task<Me?> MeAsync(int userId, CancellationToken cancellationToken) =>
        database.Users
            .Where(user => user.Id == userId && user.LeftAt == null)
            .Select(user => new Me(
                user.Id, user.DisplayName, user.Email, user.Role,
                database.GroupMembers.Count(row => row.UserId == user.Id && row.AcceptedAt == null),
                user.Role == UserRole.Admin ? database.JoinRequests.Count() : 0))
            .FirstOrDefaultAsync(cancellationToken);

    /// <summary>
    /// Clears the member's name and email address and keeps the row, so their published recipes
    /// and the variations they added show "former member". Ends their sessions, and deletes their codes, invites, drafts,
    /// food rules, the history of their recipes, pins, adds, personal notes, ratings, views, cooked rows, import jobs, notes about replaced ingredients, their own week plan
    /// and At home list and group memberships (so the view counts of other recipes drop a little, and a group they were the last member of is
    /// gone), and clears their diet, spice limit, default group and shopping days. A waiting request to join with their address goes too.
    /// Returns <see langword="false"/> when there is no such member.
    /// </summary>
    public async Task<bool> RemoveAsync(int userId, CancellationToken cancellationToken)
    {
        await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);
        var user = await database.Users.FirstOrDefaultAsync(row => row.Id == userId && row.LeftAt == null, cancellationToken);
        if (user is null)
            return false;

        var email = user.Email;
        user.DisplayName = "";
        user.Email = null;
        user.Diet = null;
        user.SpiceMax = null;
        user.DefaultGroupId = null;
        user.ShoppingDays = ShoppingDays.None;
        user.StoreChains = StoreChains.None;
        user.LeftAt = clock.GetUtcNow().UtcDateTime;
        await database.SaveChangesAsync(cancellationToken);

        // The published recipes stay, so their history goes by hand: only the author could read it.
        await database.RecipeRevisions.Where(row => database.Recipes.Any(recipe => recipe.Id == row.RecipeId && recipe.AuthorId == userId)).ExecuteDeleteAsync(cancellationToken);
        // The user row stays, so the database's cascade from the user never fires: the rules, pins, adds, notes, ratings, views, cooked rows, import jobs, ingredient notes, own week plan with its notes and ready-to-eat items, own At home list and group memberships go by hand.
        await database.FoodRules.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await database.RecipePins.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await database.RecipeAdds.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await database.RecipeNotes.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        var rated = await database.RecipeRatings.Where(row => row.UserId == userId).Select(row => row.RecipeId).ToListAsync(cancellationToken);
        await database.RecipeRatings.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await RecipeRatingOrchestrator.RecountAsync(database, database.Recipes.Where(recipe => EF.Parameter(rated).Contains(recipe.Id)), cancellationToken);
        await database.RecipeViews.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await database.CookedMeals.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await database.ImportJobs.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await database.IngredientReplacements.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        await GroupOrchestrator.RemoveMemberFromAllAsync(database, userId, cancellationToken);
        await WeekOrchestrator.DeleteOwnPlanAsync(database, userId, cancellationToken);
        await AtHomeOrchestrator.DeleteOwnListAsync(database, userId, cancellationToken);
        await DayEntryOrchestrator.LeaveAsync(database, userId, cancellationToken);
        var sessions = await database.Sessions.Where(row => row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        // The database deletes a draft's ingredient lines, steps and variations with it.
        var drafts = await database.Recipes.Where(row => row.AuthorId == userId && row.PublishedAt == null).ExecuteDeleteAsync(cancellationToken);
        await database.Invites.Where(row => row.UserId == userId || (email != null && row.Email == email)).ExecuteDeleteAsync(cancellationToken);
        if (email is not null)
        {
            var emailHash = Secrets.EmailHash(email);
            await database.SignInCodes.Where(row => row.EmailHash == emailHash).ExecuteDeleteAsync(cancellationToken);
            await database.JoinRequests.Where(row => row.Email == email).ExecuteDeleteAsync(cancellationToken);
        }

        await transaction.CommitAsync(cancellationToken);
        logger.LogInformation("User {UserId} left: {Sessions} sessions ended, {Drafts} drafts deleted", userId, sessions, drafts);
        return true;
    }

    /// <summary>The members, the invites nobody signed in with yet, and the requests to join.</summary>
    public async Task<PeopleList> PeopleAsync(CancellationToken cancellationToken)
    {
        var members = await database.Users
            .Where(user => user.LeftAt == null)
            .OrderBy(user => user.DisplayName)
            .Select(user => new PersonSummary(user.Id, user.DisplayName, user.Email, user.Role, user.LastActiveAt))
            .ToArrayAsync(cancellationToken);
        var invites = await database.Invites
            .Where(invite => invite.UserId == null)
            .OrderBy(invite => invite.CreatedAt)
            .ToArrayAsync(cancellationToken);
        var requests = await database.JoinRequests
            .OrderBy(request => request.CreatedAt)
            .ThenBy(request => request.Id)
            .Select(request => new JoinRequestSummary(
                request.Id, request.Name, request.Email, request.Note, request.Knows, request.CreatedAt,
                database.Users.Any(user => user.Email == request.Email && user.LeftAt == null),
                database.Invites.Any(invite => invite.Email == request.Email && invite.UserId == null)))
            .ToArrayAsync(cancellationToken);
        return new PeopleList(
            [.. members.Select(member => member with { LastActiveAt = Utc(member.LastActiveAt) })],
            [.. invites.Select(ToSummary)],
            [.. requests.Select(request => request with { CreatedAt = Utc(request.CreatedAt) })]);
    }

    /// <summary>Adds an invite and mails it. A request to join with the same address is deleted in the same save.</summary>
    public async Task<InviteResult> InviteAsync(int adminId, InviteRequest request, string siteUrl, CancellationToken cancellationToken)
    {
        var email = EmailAddress.Normalize(request.Email);
        if (await database.Users.AnyAsync(user => user.Email == email && user.LeftAt == null, cancellationToken))
            return InviteResult.Of(InviteOutcome.AlreadyMember);
        if (await database.Invites.AnyAsync(invite => invite.Email == email && invite.UserId == null, cancellationToken))
            return InviteResult.Of(InviteOutcome.AlreadyInvited);
        if (await budget.WaitAsync(database, MailBudget.PerDay, cancellationToken) is { } wait)
        {
            logger.LogWarning("Invite by user {UserId} refused: the day's {MailsPerDay} mails are used up", adminId, MailBudget.PerDay);
            return InviteResult.Wait(wait);
        }

        var invite = new Invite
        {
            Name = request.Name.Trim(),
            Email = email,
            Language = request.Language,
            InvitedById = adminId,
            CreatedAt = clock.GetUtcNow().UtcDateTime,
        };
        database.Invites.Add(invite);
        database.JoinRequests.RemoveRange(await database.JoinRequests.Where(row => row.Email == email).ToListAsync(cancellationToken));
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Invite {InviteId} added by user {UserId}", invite.Id, adminId);
        return await MailInviteAsync(invite, adminId, siteUrl, cancellationToken);
    }

    /// <summary>Mails an open invite again.</summary>
    public async Task<InviteResult> SendAgainAsync(int inviteId, int adminId, string siteUrl, CancellationToken cancellationToken)
    {
        var invite = await database.Invites.FirstOrDefaultAsync(row => row.Id == inviteId && row.UserId == null, cancellationToken);
        return invite is null ? InviteResult.Of(InviteOutcome.NotFound) : await MailInviteAsync(invite, adminId, siteUrl, cancellationToken);
    }

    /// <summary>
    /// Withdraws an open invite by deleting it, so its address gets no code from it and the name and
    /// address of someone who never joined are gone.
    /// </summary>
    public async Task<bool> WithdrawAsync(int inviteId, int adminId, CancellationToken cancellationToken)
    {
        var withdrawn = await database.Invites
            .Where(row => row.Id == inviteId && row.UserId == null)
            .ExecuteDeleteAsync(cancellationToken);
        if (withdrawn > 0)
        {
            logger.LogInformation("Invite {InviteId} withdrawn by user {UserId}", inviteId, adminId);
        }
        return withdrawn > 0;
    }

    private async Task<InviteResult> MailInviteAsync(Invite invite, int adminId, string siteUrl, CancellationToken cancellationToken)
    {
        if (!await budget.TryTakeAsync(database, SentMailKind.Invite, MailBudget.PerDay, cancellationToken))
        {
            logger.LogWarning("Invite {InviteId}: not mailed, the day's {MailsPerDay} mails are used up", invite.Id, MailBudget.PerDay);
            return InviteResult.Wait(await budget.WaitAsync(database, MailBudget.PerDay, cancellationToken) ?? TimeSpan.FromMinutes(1));
        }

        var inviter = await database.Users.Where(user => user.Id == adminId).Select(user => user.DisplayName).FirstAsync(cancellationToken);
        try
        {
            await mail.SendAsync(LoginMails.Invite(invite.Language, invite.Email, invite.Name, inviter, siteUrl), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Invite {InviteId}: the mail failed", invite.Id);
            return InviteResult.Of(InviteOutcome.MailFailed);
        }

        invite.LastSentAt = clock.GetUtcNow().UtcDateTime;
        await database.SaveChangesAsync(cancellationToken);
        logger.LogInformation("Invite {InviteId} mailed by user {UserId}", invite.Id, adminId);
        return new InviteResult(InviteOutcome.Sent, ToSummary(invite), null);
    }

    private InviteSummary ToSummary(Invite invite) =>
        new(invite.Id, invite.Name, invite.Email, Utc(invite.CreatedAt), InviteRules.IsExpired(invite, clock.GetUtcNow().UtcDateTime));

    // SQLite gives back times without a kind. They are UTC, and the JSON must say so.
    private static DateTime Utc(DateTime time) => DateTime.SpecifyKind(time, DateTimeKind.Utc);

    private static DateTime? Utc(DateTime? time) => time is { } value ? Utc(value) : null;
}

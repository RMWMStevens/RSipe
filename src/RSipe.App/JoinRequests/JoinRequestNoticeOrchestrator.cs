using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RSipe.App.Login;
using RSipe.App.Push;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Accounts;
using RSipe.Lib.Mail;

namespace RSipe.App.JoinRequests;

/// <summary>
/// Tells the admin about requests to join: a push to their devices with that switch on, and, for requests no push service
/// took a notification for, a list mail. Also deletes requests without an answer. A request keeps the time the admin was
/// told (<see cref="JoinRequest.ToldAt"/>), so a failed push or mail, or a restart, loses none.
/// Docs: docs/features/join-requests.md.
/// </summary>
public sealed class JoinRequestNoticeOrchestrator(
    RSipeDbContext database,
    PushOrchestrator push,
    MailBudget budget,
    IMailSender mail,
    IOptions<LoginOptions> login,
    TimeProvider clock,
    ILogger<JoinRequestNoticeOrchestrator> logger)
{
    /// <summary>How long a request without an answer is kept.</summary>
    public static readonly TimeSpan Keep = TimeSpan.FromDays(30);

    /// <summary>How long a new request waits before a list mail may name it, so its push gets its turn first.</summary>
    public static readonly TimeSpan Grace = TimeSpan.FromMinutes(5);

    /// <summary>The least time between two list mails, so at most 3 go out in 24 hours.</summary>
    public static readonly TimeSpan ListInterval = TimeSpan.FromHours(8);

    /// <summary>No list mail goes out while this many mails, of any kind, went out in the last 24 hours.</summary>
    public const int ListMailLimit = 5;

    /// <summary>How long a push service keeps the push for a device that is away.</summary>
    public static readonly TimeSpan TimeToLive = TimeSpan.FromDays(1);

    // The site's address for the link in the list mail: the job that sends it has no request to read it from.
    private const string PeopleUrl = "https://rsipe.com" + JoinRequestNoticeText.Opens;

    /// <summary>
    /// Sends the push about a new request to each device of an admin that has join requests on. A push service that took one
    /// marks the request as told.
    /// </summary>
    public async Task PushAsync(int requestId, CancellationToken cancellationToken)
    {
        var name = await database.JoinRequests
            .Where(row => row.Id == requestId && row.ToldAt == null)
            .Select(row => row.Name)
            .FirstOrDefaultAsync(cancellationToken);
        if (name is null)
            return;

        var admins = await database.Users
            .Where(user => user.Role == UserRole.Admin && user.LeftAt == null)
            .Select(user => user.Id)
            .ToListAsync(cancellationToken);
        var devices = new List<PushSubscription>();
        foreach (var admin in admins)
        {
            var all = await push.DevicesAsync(admin, invitesOnly: false, cancellationToken);
            devices.AddRange(all.Where(device => device.JoinRequests));
        }

        if (devices.Count == 0)
            return;

        var others = await database.JoinRequests.CountAsync(cancellationToken) - 1;
        var taken = await push.SendToAllAsync(
            devices,
            language => new PushMessage(
                JoinRequestNoticeText.Title(language),
                JoinRequestNoticeText.Body(language, name, others),
                JoinRequestNoticeText.Tag,
                Opens: JoinRequestNoticeText.Opens),
            TimeToLive,
            $"Join request notice {requestId}",
            cancellationToken);
        if (taken > 0)
        {
            await MarkToldAsync([requestId], cancellationToken);
        }
    }

    /// <summary>Deletes the requests older than <see cref="Keep"/>, then sends the list mail when one is due.</summary>
    public async Task SweepAsync(CancellationToken cancellationToken)
    {
        var cutoff = clock.GetUtcNow().UtcDateTime - Keep;
        var deleted = await database.JoinRequests.Where(row => row.CreatedAt <= cutoff).ExecuteDeleteAsync(cancellationToken);
        if (deleted > 0)
        {
            logger.LogInformation("Deleted {JoinRequests} join requests without an answer", deleted);
        }

        await SendListAsync(cancellationToken);
    }

    private async Task SendListAsync(CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var createdBefore = now - Grace;
        var waiting = await database.JoinRequests.AsNoTracking()
            .Where(row => row.ToldAt == null && row.CreatedAt <= createdBefore)
            .OrderBy(row => row.CreatedAt)
            .ThenBy(row => row.Id)
            .ToListAsync(cancellationToken);
        if (waiting.Count == 0 || login.Value.AdminEmail is not { Length: > 0 } adminEmail)
            return;

        var lastBefore = now - ListInterval;
        if (await database.SentMails.AnyAsync(row => row.Kind == SentMailKind.JoinRequestList && row.SentAt > lastBefore, cancellationToken)
            || !await budget.TryTakeAsync(database, SentMailKind.JoinRequestList, ListMailLimit, cancellationToken))
        {
            return;
        }

        var to = EmailAddress.Normalize(adminEmail);
        var language = await database.Users
            .Where(user => user.Email == to)
            .Select(user => user.MailLanguage)
            .FirstOrDefaultAsync(cancellationToken);
        try
        {
            await mail.SendAsync(LoginMails.JoinRequestList(language, to, waiting, PeopleUrl), cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The list mail of {JoinRequests} join requests failed", waiting.Count);
            return;
        }

        await MarkToldAsync([.. waiting.Select(row => row.Id)], cancellationToken);
        logger.LogInformation("List mail of {JoinRequests} join requests sent", waiting.Count);
    }

    private Task<int> MarkToldAsync(List<int> ids, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return database.JoinRequests
            .Where(row => ids.Contains(row.Id))
            .ExecuteUpdateAsync(set => set.SetProperty(row => row.ToldAt, now), cancellationToken);
    }
}

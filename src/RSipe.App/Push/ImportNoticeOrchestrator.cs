using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Login;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Push;

namespace RSipe.App.Push;

/// <summary>
/// Sends the push of a photo import whose read ended: "ready to check" with the recipe's name, or "could not be read". It goes to
/// every device of the member that has a push subscription (a reminder, invitations or both), in the language of that device. A
/// device of an ended session gets nothing. A tap opens Home. See docs/features/photo-import.md.
/// </summary>
public sealed class ImportNoticeOrchestrator(
    RSipeDbContext database,
    PushOrchestrator push,
    IPushSender sender,
    TimeProvider clock,
    ILogger<ImportNoticeOrchestrator> logger)
{
    /// <summary>How long a push service keeps the push for a device that is away.</summary>
    public static readonly TimeSpan TimeToLive = TimeSpan.FromDays(1);

    /// <summary>
    /// Sends the push. A device whose push fails is logged and left alone; one that the push service dropped (404 or 410) is
    /// deleted.
    /// </summary>
    public async Task SendAsync(int userId, int jobId, bool done, string? recipeName, CancellationToken cancellationToken)
    {
        var sessionsSince = clock.GetUtcNow().UtcDateTime - Sessions.Lifetime;
        var devices = await database.PushSubscriptions.AsNoTracking()
            .Join(
                database.Sessions.Where(session => session.UserId == userId && session.LastUsedAt > sessionsSince),
                row => row.SessionId,
                session => session.Id,
                (row, _) => row)
            .ToListAsync(cancellationToken);
        if (devices.Count == 0)
        {
            return;
        }

        var keys = await push.KeysAsync(cancellationToken);
        foreach (var device in devices)
        {
            var message = new PushMessage(
                ImportNoticeText.Title(device.Language, done),
                ImportNoticeText.Body(device.Language, done, recipeName),
                ImportNoticeText.Tag(jobId),
                Opens: ImportNoticeText.Opens);
            var payload = JsonSerializer.SerializeToUtf8Bytes(message, PushMessageJsonContext.Default.PushMessage);
            try
            {
                var outcome = await sender.SendAsync(new PushTarget(device.Endpoint, device.P256dh, device.Auth), keys, payload, TimeToLive, cancellationToken);
                if (outcome == PushOutcome.Gone)
                {
                    await push.DropAsync(device.Id, cancellationToken);
                    continue;
                }

                logger.LogInformation("Import notice for job {JobId} to subscription {SubscriptionId}: {Outcome}", jobId, device.Id, outcome);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One device's failure does not stop the others.
                logger.LogError(exception, "Import notice for job {JobId} to subscription {SubscriptionId} failed", jobId, device.Id);
            }
        }
    }
}

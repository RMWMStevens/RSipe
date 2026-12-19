using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Groups;
using RSipe.App.Login;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Push;

namespace RSipe.App.Push;

/// <summary>
/// Sends the notice of one invitation to the devices of the invited member that turned invitation notices on. A device
/// of an ended session gets nothing. The notice shows what the member sees in the app before they accept: the group's
/// name and the names of the people who accepted, nothing else. See docs/features/group-invitation-notices.md.
/// </summary>
public sealed class InviteNoticeOrchestrator(
    RSipeDbContext database,
    GroupOrchestrator groups,
    PushOrchestrator push,
    IPushSender sender,
    TimeProvider clock,
    ILogger<InviteNoticeOrchestrator> logger)
{
    /// <summary>How long a push service keeps a notice for a device that is away. An invitation waits for an answer anyway.</summary>
    public static readonly TimeSpan TimeToLive = TimeSpan.FromDays(1);

    /// <summary>
    /// Sends the notice. A device whose push fails is logged and left alone; one that the push service dropped (404 or
    /// 410) is deleted. Nothing is sent when the invitation is answered or gone by now.
    /// </summary>
    public async Task SendAsync(InviteMade invite, CancellationToken cancellationToken)
    {
        var sessionsSince = clock.GetUtcNow().UtcDateTime - Sessions.Lifetime;
        var devices = await database.PushSubscriptions.AsNoTracking()
            .Where(row => row.Invites)
            .Join(
                database.Sessions.Where(session => session.UserId == invite.UserId && session.LastUsedAt > sessionsSince),
                row => row.SessionId,
                session => session.Id,
                (row, _) => row)
            .ToListAsync(cancellationToken);
        if (devices.Count == 0)
        {
            return;
        }

        var invitation = (await groups.InvitationsAsync(invite.UserId, cancellationToken)).FirstOrDefault(row => row.GroupId == invite.GroupId);
        if (invitation is null)
        {
            return;
        }

        var keys = await push.KeysAsync(cancellationToken);
        foreach (var device in devices)
        {
            var message = new PushMessage(
                InviteNoticeText.Title(device.Language, invitation.Name),
                InviteNoticeText.Body(device.Language, invitation.AcceptedNames),
                InviteNoticeText.Tag(invitation.GroupId),
                InviteNoticeText.Notice(device.Language, invitation.GroupId, invitation.Name));
            var payload = JsonSerializer.SerializeToUtf8Bytes(message, PushMessageJsonContext.Default.PushMessage);
            try
            {
                await SendToAsync(device, keys, payload, invitation.GroupId, cancellationToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One device's failure does not stop the others.
                logger.LogError(exception, "Invitation notice for group {GroupId} to subscription {SubscriptionId} failed", invitation.GroupId, device.Id);
            }
        }
    }

    private async Task SendToAsync(PushSubscription device, VapidKeys keys, byte[] payload, int groupId, CancellationToken cancellationToken)
    {
        var outcome = await sender.SendAsync(new PushTarget(device.Endpoint, device.P256dh, device.Auth), keys, payload, TimeToLive, cancellationToken);
        if (outcome == PushOutcome.Gone)
        {
            await database.PushSubscriptions.Where(other => other.Id == device.Id).ExecuteDeleteAsync(cancellationToken);
            logger.LogInformation("Push subscription {SubscriptionId} deleted: the push service dropped it", device.Id);
            return;
        }

        logger.LogInformation("Invitation notice for group {GroupId} to subscription {SubscriptionId}: {Outcome}", groupId, device.Id, outcome);
    }
}

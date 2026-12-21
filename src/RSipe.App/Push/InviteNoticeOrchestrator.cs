using System.Text.Json;
using RSipe.App.Groups;
using RSipe.Lib.Push;

namespace RSipe.App.Push;

/// <summary>
/// Sends the notice of one invitation to the devices of the invited member that turned invitation notices on. A device
/// of an ended session gets nothing. The notice shows what the member sees in the app before they accept: the group's
/// name and the names of the people who accepted, nothing else. See docs/features/group-invitation-notices.md.
/// </summary>
public sealed class InviteNoticeOrchestrator(
    GroupOrchestrator groups,
    PushOrchestrator push,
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
        var devices = await push.DevicesAsync(invite.UserId, invitesOnly: true, cancellationToken);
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
                var outcome = await push.SendToAsync(device, keys, payload, TimeToLive, cancellationToken);
                if (outcome != PushOutcome.Gone)
                {
                    logger.LogInformation("Invitation notice for group {GroupId} to subscription {SubscriptionId}: {Outcome}", invitation.GroupId, device.Id, outcome);
                }
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                // One device's failure does not stop the others.
                logger.LogError(exception, "Invitation notice for group {GroupId} to subscription {SubscriptionId} failed", invitation.GroupId, device.Id);
            }
        }
    }
}

using RSipe.App.Groups;
using RSipe.App.Hosting;

namespace RSipe.App.Push;

/// <summary>
/// Sends the notice of one invitation to the devices of the invited member that turned invitation notices on. A device
/// of an ended session gets nothing. The notice shows what the member sees in the app before they accept: the group's
/// name and the names of the people who accepted, nothing else. A group sends a person at most one notice a day, so
/// inviting, taking back and inviting again can't send a row of them. See docs/features/group-invitation-notices.md.
/// </summary>
public sealed class InviteNoticeOrchestrator(
    GroupOrchestrator groups,
    PushOrchestrator push,
    RequestLimits limits)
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

        // Counted only here, so a day without a device or with an invitation taken back in time uses up nothing.
        if (limits.TryCount($"invite-notice:{invite.GroupId}:{invite.UserId}", 1, TimeSpan.FromDays(1)) is not null)
        {
            return;
        }

        await push.SendToAllAsync(
            devices,
            language => new PushMessage(
                InviteNoticeText.Title(language, invitation.Name),
                InviteNoticeText.Body(language, invitation.AcceptedNames),
                InviteNoticeText.Tag(invitation.GroupId),
                InviteNoticeText.Notice(language, invitation.GroupId, invitation.Name)),
            TimeToLive,
            $"Invitation notice for group {invitation.GroupId}",
            cancellationToken);
    }
}

namespace RSipe.App.Push;

/// <summary>
/// Sends the push of a photo import whose read ended: "ready to check" with the recipe's name, or "Photo import failed". It goes to
/// every device of the member that has a push subscription (a reminder, invitations or both), in the language of that device. A
/// device of an ended session gets nothing. A tap opens Home. See docs/features/photo-import.md.
/// </summary>
public sealed class ImportNoticeOrchestrator(PushOrchestrator push)
{
    /// <summary>How long a push service keeps the push for a device that is away.</summary>
    public static readonly TimeSpan TimeToLive = TimeSpan.FromDays(1);

    /// <summary>
    /// Sends the push. A device whose push fails is logged and left alone; one that the push service dropped (404 or 410) is
    /// deleted.
    /// </summary>
    public async Task SendAsync(int userId, int jobId, bool done, string? recipeName, CancellationToken cancellationToken)
    {
        var devices = await push.DevicesAsync(userId, invitesOnly: false, cancellationToken);
        if (devices.Count == 0)
        {
            return;
        }

        await push.SendToAllAsync(
            devices,
            language => new PushMessage(
                ImportNoticeText.Title(language, done),
                ImportNoticeText.Body(language, done, recipeName),
                ImportNoticeText.Tag(jobId),
                Opens: ImportNoticeText.Opens),
            TimeToLive,
            $"Import notice for job {jobId}",
            cancellationToken);
    }
}

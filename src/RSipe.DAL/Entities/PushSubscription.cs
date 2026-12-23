using RSipe.Lib.Push;

namespace RSipe.DAL.Entities;

/// <summary>
/// The Web Push subscription of one signed-in device, with what it is for: the freezer reminder (a time), group
/// invitation notices (<see cref="Invites"/>) and/or join request notices (<see cref="JoinRequests"/>), and the
/// language. It belongs to the device's session, so the database
/// deletes it with the session: at sign-out, on all devices, and when the member leaves.
/// See docs/features/freezer-reminders.md.
/// </summary>
public sealed class PushSubscription
{
    public int Id { get; set; }

    public int SessionId { get; set; }

    /// <summary>The push service's address for this browser. Whoever has it can send to the device, so no log holds it.</summary>
    public string Endpoint { get; set; } = "";

    /// <summary>The browser's public key, base64url.</summary>
    public string P256dh { get; set; } = "";

    /// <summary>The browser's authentication secret, base64url.</summary>
    public string Auth { get; set; } = "";

    /// <summary>
    /// The minute of the day in Amsterdam at which to remind, or <see cref="PushRules.NoReminder"/> for a device that has
    /// only notices.
    /// </summary>
    public int Minutes { get; set; }

    /// <summary>Whether the device gets a notification when someone invites the member to a group.</summary>
    public bool Invites { get; set; }

    /// <summary>Whether the device gets a notification about a new request to join. Only an admin's device gets one.</summary>
    public bool JoinRequests { get; set; }

    /// <summary>"nl" or "en".</summary>
    public string Language { get; set; } = "";

    /// <summary>The Amsterdam day of the last check that is done, whether it sent a push or found nothing to move.</summary>
    public DateOnly? CheckedOn { get; set; }
}

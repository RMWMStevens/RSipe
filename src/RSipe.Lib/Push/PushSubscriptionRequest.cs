namespace RSipe.Lib.Push;

/// <summary>
/// A device's push subscription and what it is for: the browser's push service address and its two keys (base64url),
/// the minute of the day in Amsterdam at which to send the freezer reminder (<see langword="null"/>: no reminder),
/// whether to send group invitations (<see cref="Invites"/>) and, to the admin, new requests to join
/// (<see cref="JoinRequests"/>), and the app's language ("nl" or "en"). At least one of the three is on; a device with
/// none is removed instead.
/// </summary>
public sealed record PushSubscriptionRequest(
    string Endpoint, string P256dh, string Auth, int? Minutes, string Language, bool Invites = false, bool JoinRequests = false);

/// <summary>The server's VAPID public key (base64url), which the browser needs to subscribe.</summary>
public sealed record PushKeyAnswer(string PublicKey);

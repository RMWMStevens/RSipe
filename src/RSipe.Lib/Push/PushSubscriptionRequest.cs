namespace RSipe.Lib.Push;

/// <summary>
/// A device's push subscription and its reminder: the browser's push service address and its two keys (base64url),
/// the minute of the day in Amsterdam at which to remind, and the app's language ("nl" or "en").
/// </summary>
public sealed record PushSubscriptionRequest(string Endpoint, string P256dh, string Auth, int Minutes, string Language);

/// <summary>The server's VAPID public key (base64url), which the browser needs to subscribe.</summary>
public sealed record PushKeyAnswer(string PublicKey);

namespace RSipe.Lib.Push;

/// <summary>The server's VAPID key pair (RFC 8292), both base64url: the public point and the private number.</summary>
public sealed record VapidKeys(string PublicKey, string PrivateKey);

/// <summary>Where a push goes: the push service address and the browser's two keys (base64url).</summary>
public sealed record PushTarget(string Endpoint, string P256dh, string Auth);

public enum PushOutcome
{
    /// <summary>The push service took the message.</summary>
    Sent,

    /// <summary>The subscription is gone (404 or 410): delete it.</summary>
    Gone,

    /// <summary>Anything else: it may work later.</summary>
    Failed,
}

/// <summary>Sends Web Push messages. The one implementation is in RSipe.Providers.WebPush.</summary>
public interface IPushSender
{
    /// <summary>Makes a new VAPID key pair.</summary>
    VapidKeys NewKeys();

    /// <summary>
    /// Encrypts <paramref name="payload"/> for the browser and hands it to its push service, which keeps it at most
    /// <paramref name="timeToLive"/> while the device is away. Returns <see cref="PushOutcome.Failed"/> instead of
    /// throwing when the service can't be reached or refuses.
    /// </summary>
    Task<PushOutcome> SendAsync(PushTarget target, VapidKeys keys, byte[] payload, TimeSpan timeToLive, CancellationToken cancellationToken);
}

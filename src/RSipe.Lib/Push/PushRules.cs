using System.Buffers.Text;

namespace RSipe.Lib.Push;

/// <summary>The rules of a push subscription.</summary>
public static class PushRules
{
    public const int EndpointMax = 2048;

    /// <summary>A reminder's time is a minute of the day in steps of this many minutes.</summary>
    public const int MinutesStep = 15;

    /// <summary>20:00, the time a new reminder has.</summary>
    public const int DefaultMinutes = 20 * 60;

    private const int MinutesPerDay = 24 * 60;

    /// <summary>
    /// The stored time of a device with no freezer reminder: past the last minute of the day, so no reminder is ever due
    /// for it, also in a release that does not know about invitation notices.
    /// </summary>
    public const int NoReminder = MinutesPerDay;

    // An uncompressed P-256 point (0x04, X, Y) and the authentication secret of RFC 8291.
    private const int P256dhBytes = 65;
    private const int AuthBytes = 16;

    // The server sends a POST to the endpoint a client gives, so it takes only the browsers' own push services:
    // anything else would let a member make the server call an address of their choice.
    private static readonly string[] Hosts =
    [
        "fcm.googleapis.com",                  // Chrome, Brave, Opera, Samsung Internet
        "jmt17.google.com",                    // Chrome
        "updates.push.services.mozilla.com",   // Firefox
    ];

    private static readonly string[] HostSuffixes =
    [
        ".notify.windows.com",                 // Edge (Windows Notification Service)
        ".push.apple.com",                     // Safari
    ];

    /// <summary>
    /// Returns the name of the first field of <paramref name="request"/> that breaks a rule (<c>endpoint</c>,
    /// <c>keys</c>, <c>time</c>, <c>purpose</c> or <c>language</c>), or <see langword="null"/> when it is fine.
    /// </summary>
    public static string? Problem(PushSubscriptionRequest request)
    {
        if (!IsPushService(request.Endpoint))
        {
            return "endpoint";
        }

        if (!IsKey(request.P256dh, P256dhBytes, out var point) || point[0] != 0x04 || !IsKey(request.Auth, AuthBytes, out _))
        {
            return "keys";
        }

        if (request.Minutes is { } minutes && (minutes is < 0 or >= MinutesPerDay || minutes % MinutesStep != 0))
        {
            return "time";
        }

        // A device that wants none of the three has no subscription: it is removed, not saved.
        if (request.Minutes is null && !request.Invites && !request.JoinRequests)
        {
            return "purpose";
        }

        return request.Language is "nl" or "en" ? null : "language";
    }

    /// <summary>True for an https address on one of the browsers' push services, on the usual port.</summary>
    public static bool IsPushService(string? endpoint) =>
        endpoint is { Length: > 0 and <= EndpointMax }
        && Uri.TryCreate(endpoint, UriKind.Absolute, out var url)
        && url.Scheme == Uri.UriSchemeHttps
        && url.IsDefaultPort
        && url.UserInfo.Length == 0
        && (Hosts.Contains(url.IdnHost, StringComparer.OrdinalIgnoreCase)
            || HostSuffixes.Any(suffix => url.IdnHost.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)));

    private static bool IsKey(string? text, int length, out byte[] bytes)
    {
        bytes = [];
        if (text is null || text.Length > 2 * length || !Base64Url.IsValid(text, out var decoded) || decoded != length)
        {
            return false;
        }

        bytes = Base64Url.DecodeFromChars(text);
        return true;
    }
}

using System.Collections.Concurrent;
using System.Security.Cryptography;
using Microsoft.AspNetCore.WebUtilities;

namespace RSipe.App.Login;

/// <summary>
/// Remembers, in memory, which code requests had a mail that failed, so the sign-in page can say so.
/// Every request gets a random id, also an address that is no member. Only a failure is stored, for
/// <see cref="Lifetime"/>: a mail that went, a stranger's request and an id nobody knows all look
/// the same (not failed), so the answer shows nothing about who is a member, except that the mail
/// to a member failed. A restart forgets them, which is fine for ten minutes of a sign-in.
/// </summary>
public sealed class FailedCodeMails(TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private const int MaxIdLength = 64;

    private readonly ConcurrentDictionary<string, DateTimeOffset> _failedUntil = new(StringComparer.Ordinal);

    /// <summary>Returns a new random id: 16 bytes, as 22 URL-safe characters.</summary>
    public static string NewId() => WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(16));

    public void MarkFailed(string id)
    {
        var now = clock.GetUtcNow();
        foreach (var (other, until) in _failedUntil)
        {
            if (until <= now)
                _failedUntil.TryRemove(other, out _);
        }

        _failedUntil[id] = now + Lifetime;
    }

    public bool IsFailed(string id) =>
        id.Length <= MaxIdLength && _failedUntil.TryGetValue(id, out var until) && until > clock.GetUtcNow();
}

using System.Collections.Concurrent;
using RSipe.Lib.Text;

namespace RSipe.App.Login;

/// <summary>
/// Remembers, in memory, which code requests had a mail that failed, so the sign-in page can say so.
/// Every request gets a <see cref="RandomName"/> as its id, also a request for an address that is no member. Only
/// a failure is stored, for <see cref="Lifetime"/>: a mail that went, a stranger's request and an id
/// nobody knows all look the same (not failed), so the answer shows nothing about who is a member,
/// except that the mail to a member failed. A restart forgets them, which is fine for ten minutes
/// of a sign-in. Each failure keeps the row id of its code, so that a request for a new code can skip
/// the wait that code started.
/// </summary>
public sealed class FailedCodeMails(TimeProvider clock)
{
    public static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<string, (int CodeId, DateTimeOffset Until)> _failed = new(StringComparer.Ordinal);

    public void MarkFailed(string id, int codeId)
    {
        var now = clock.GetUtcNow();
        foreach (var (other, failure) in _failed)
        {
            if (failure.Until <= now)
            {
                _failed.TryRemove(other, out _);
            }
        }

        _failed[id] = (codeId, now + Lifetime);
    }

    public bool IsFailed(string id) => FailedCodeId(id) is not null;

    /// <summary>Returns the code of the request's failed mail, or <see langword="null"/> when no failure is known.</summary>
    public int? FailedCodeId(string id) =>
        _failed.TryGetValue(id, out var failure) && failure.Until > clock.GetUtcNow() ? failure.CodeId : null;
}

using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.DAL.Entities;

namespace RSipe.App.Login;

/// <summary>
/// The app's limit of <see cref="PerDay"/> mails in any 24 hours, codes and invites together,
/// counted in <c>SentMails</c> so a restart does not reset it. Migadu allows 20 a day for all of
/// Roel's domains together, so RSipe keeps half. Sign-in codes stop earlier (<see cref="CodeLimit"/>),
/// so requests from outside can't use up the mails for invites, or one address the mails of the others.
/// </summary>
public sealed class MailBudget(TimeProvider clock)
{
    public const int PerDay = 10;

    /// <summary>Codes stop at this many mails, so 2 of the <see cref="PerDay"/> stay for invites.</summary>
    public const int CodeMailLimit = 8;

    /// <summary>The limit for an address that asked for <see cref="RepeatAfter"/> codes or more in the last 24 hours.</summary>
    public const int RepeatCodeMailLimit = 6;

    public const int RepeatAfter = 2;

    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    // One process writes the database, so a lock in memory makes count-then-add safe.
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>
    /// The mails in any 24 hours at which the codes of an address stop, by the codes that address asked
    /// for before this one in the same 24 hours.
    /// </summary>
    public static int CodeLimit(int earlierCodes) => earlierCodes >= RepeatAfter ? RepeatCodeMailLimit : CodeMailLimit;

    /// <summary>
    /// Returns how long until fewer than <paramref name="limit"/> mails went out in 24 hours, or
    /// <see langword="null"/> when a mail may go out now.
    /// </summary>
    public async Task<TimeSpan?> WaitAsync(RSipeDbContext database, int limit, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        // Invites count up to PerDay, so this is at most that many rows.
        var sent = await database.SentMails
            .Where(mail => mail.SentAt > now - Day)
            .OrderBy(mail => mail.SentAt)
            .Select(mail => mail.SentAt)
            .ToListAsync(cancellationToken);
        return sent.Count < limit ? null : sent[sent.Count - limit] + Day - now;
    }

    /// <summary>
    /// Counts one mail of <paramref name="kind"/> and returns <see langword="true"/>, or returns
    /// <see langword="false"/> when <paramref name="limit"/> mails went out in the last 24 hours.
    /// </summary>
    public async Task<bool> TryTakeAsync(RSipeDbContext database, SentMailKind kind, int limit, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (await WaitAsync(database, limit, cancellationToken) is not null)
                return false;

            database.SentMails.Add(new SentMail { Kind = kind, SentAt = clock.GetUtcNow().UtcDateTime });
            await database.SaveChangesAsync(cancellationToken);
            return true;
        }
        finally
        {
            _lock.Release();
        }
    }
}

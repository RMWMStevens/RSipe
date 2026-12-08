using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.DAL.Entities;

namespace RSipe.App.Login;

/// <summary>
/// The app's limit of <see cref="PerDay"/> mails in any 24 hours, codes and invites together,
/// counted in <c>SentMails</c> so a restart does not reset it. Migadu allows 20 a day for all of
/// Roel's domains together, so RSipe keeps half.
/// </summary>
public sealed class MailBudget(TimeProvider clock)
{
    public const int PerDay = 10;

    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    // One process writes the database, so a lock in memory makes count-then-add safe.
    private readonly SemaphoreSlim _lock = new(1, 1);

    /// <summary>Returns how long until a mail may go out again, or <see langword="null"/> when one may go out now.</summary>
    public async Task<TimeSpan?> WaitAsync(RSipeDbContext database, CancellationToken cancellationToken)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        var sent = await database.SentMails
            .Where(mail => mail.SentAt > now - Day)
            .OrderBy(mail => mail.SentAt)
            .Select(mail => mail.SentAt)
            .Take(PerDay)
            .ToListAsync(cancellationToken);
        return sent.Count < PerDay ? null : sent[0] + Day - now;
    }

    /// <summary>
    /// Counts one mail of <paramref name="kind"/> and returns <see langword="true"/>, or returns
    /// <see langword="false"/> when the day's mails are used up.
    /// </summary>
    public async Task<bool> TryTakeAsync(RSipeDbContext database, SentMailKind kind, CancellationToken cancellationToken)
    {
        await _lock.WaitAsync(cancellationToken);
        try
        {
            if (await WaitAsync(database, cancellationToken) is not null)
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

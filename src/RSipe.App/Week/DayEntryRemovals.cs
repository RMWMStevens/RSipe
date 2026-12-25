using System.Collections.Concurrent;
using RSipe.DAL.Entities;

namespace RSipe.App.Week;

/// <summary>
/// The entries just taken off a day, so an Undo can put one back with what "Eaten" took: a create cannot say that.
/// Held in memory for <see cref="Held"/>, one per app; after a restart such an Undo answers that it did not save.
/// </summary>
public sealed class DayEntryRemovals(TimeProvider clock)
{
    /// <summary>Far longer than the message with the Undo button shows.</summary>
    public static readonly TimeSpan Held = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<int, (DayEntryRow Row, DateTimeOffset Until)> _held = new();

    public void Add(DayEntryRow row)
    {
        var now = clock.GetUtcNow();
        foreach (var (id, held) in _held)
        {
            if (held.Until <= now)
            {
                _held.TryRemove(id, out _);
            }
        }

        _held[row.Id] = (row, now + Held);
    }

    /// <summary>Returns the entry, or <see langword="null"/> when it is not held.</summary>
    public DayEntryRow? Find(int id) => _held.TryGetValue(id, out var held) && clock.GetUtcNow() < held.Until ? held.Row : null;

    /// <summary>Lets the entry go. False when another call did, so two Undos put it back once.</summary>
    public bool Take(int id) => _held.TryRemove(id, out _);
}

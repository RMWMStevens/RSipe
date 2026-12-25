using System.Collections.Concurrent;
using RSipe.DAL.Entities;

namespace RSipe.App.AtHome;

/// <summary>What one Cooked save took off an At home list: each row as it was before, and the packs taken.</summary>
public sealed record AtHomeTake(int Me, int? Group, IReadOnlyList<(AtHomeRow Row, int Packs)> Rows);

/// <summary>
/// What Cooked saves just took off At home lists, so an Undo can put it back. Held in memory for
/// <see cref="AtHomeRemovals.Held"/>, one per app, as the removals are; after a restart such an Undo removes the
/// cooked marks and answers that At home was not put back.
/// </summary>
public sealed class AtHomeTakes(TimeProvider clock)
{
    private sealed record Held(AtHomeTake Take, DateTimeOffset Until)
    {
        public bool Used { get; set; }
    }

    private readonly ConcurrentDictionary<Guid, Held> _takes = new();

    /// <summary>Holds what a save took off; the returned id is the save's to Undo with.</summary>
    public Guid Add(AtHomeTake take)
    {
        var now = clock.GetUtcNow();
        foreach (var (key, held) in _takes)
        {
            if (held.Until <= now)
            {
                _takes.TryRemove(key, out _);
            }
        }

        var id = Guid.NewGuid();
        _takes[id] = new Held(take, now + AtHomeRemovals.Held);
        return id;
    }

    /// <summary>
    /// Claims what <paramref name="id"/> holds for an Undo by the member who saved. False when it is not known any
    /// more. <paramref name="take"/> is null when an earlier Undo already put it back.
    /// </summary>
    public bool TryClaim(Guid id, int me, out AtHomeTake? take)
    {
        take = null;
        if (!_takes.TryGetValue(id, out var held) || held.Take.Me != me || held.Until <= clock.GetUtcNow())
        {
            return false;
        }

        lock (held)
        {
            if (!held.Used)
            {
                held.Used = true;
                take = held.Take;
            }
        }

        return true;
    }

    /// <summary>Gives a claim back, when putting it on the list did not save.</summary>
    public void Release(Guid id)
    {
        if (_takes.TryGetValue(id, out var held))
        {
            lock (held)
            {
                held.Used = false;
            }
        }
    }
}

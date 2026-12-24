using System.Collections.Concurrent;

namespace RSipe.App.AtHome;

/// <summary>
/// The ingredients just taken off a list, so an Undo can put them back: an add refuses an ingredient the caller does
/// not see (<see cref="AtHomeOrchestrator.AddAsync"/>), and the removed row can be what showed it to them. Held in
/// memory for <see cref="Held"/>, one per app; after a restart such an Undo answers that it did not save.
/// </summary>
public sealed class AtHomeRemovals(TimeProvider clock)
{
    /// <summary>Far longer than the message with the Undo button shows.</summary>
    public static readonly TimeSpan Held = TimeSpan.FromMinutes(10);

    private readonly ConcurrentDictionary<(int? Group, int? Owner, int Ingredient), DateTimeOffset> _until = new();

    /// <summary>Records that the ingredient left a group's list, or with a null group the member's own.</summary>
    public void Add(int? group, int me, int ingredient)
    {
        var now = clock.GetUtcNow();
        foreach (var (key, until) in _until)
        {
            if (until <= now)
            {
                _until.TryRemove(key, out _);
            }
        }

        _until[Key(group, me, ingredient)] = now + Held;
    }

    /// <summary>Returns true when the ingredient left that list less than <see cref="Held"/> ago.</summary>
    public bool Holds(int? group, int me, int ingredient) =>
        _until.TryGetValue(Key(group, me, ingredient), out var until) && clock.GetUtcNow() < until;

    // A group's list is the group's; only a member's own list has an owner.
    private static (int?, int?, int) Key(int? group, int me, int ingredient) => (group, group is null ? me : null, ingredient);
}

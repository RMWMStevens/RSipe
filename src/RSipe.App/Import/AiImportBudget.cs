namespace RSipe.App.Import;

/// <summary>
/// Counts the AI imports (photo and text) of the current UTC day: at most <see cref="PerMember"/> for one member and
/// <see cref="Total"/> for all members together. In memory, so a restart starts the day again. <c>RequestLimits</c> counts
/// a sliding window, not the calendar day, so this is a counter of its own.
/// </summary>
public sealed class AiImportBudget(TimeProvider clock)
{
    public const int PerMember = 20;
    public const int Total = 100;

    private readonly object _lock = new();
    private readonly Dictionary<int, int> _perMember = [];
    private DateOnly _day;
    private int _total;

    /// <summary>Takes one import for the member. Returns null when it is allowed, else the time until the day ends.</summary>
    public TimeSpan? TryTake(int memberId)
    {
        lock (_lock)
        {
            var now = clock.GetUtcNow().UtcDateTime;
            var today = DateOnly.FromDateTime(now);
            if (today != _day)
            {
                _day = today;
                _total = 0;
                _perMember.Clear();
            }

            _perMember.TryGetValue(memberId, out var used);
            if (used >= PerMember || _total >= Total)
                return today.AddDays(1).ToDateTime(TimeOnly.MinValue) - now;

            _perMember[memberId] = used + 1;
            _total++;
            return null;
        }
    }
}

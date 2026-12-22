namespace RSipe.App.Hosting;

/// <summary>
/// Counts calls per key (a client address, a member, or a group and member) in memory, over a sliding window: at
/// most <c>limit</c> calls in any <c>window</c> of a day at most. A restart empties it: the limits that must survive
/// one are counted in the database. On <see cref="TimeProvider"/>, so a test can move the clock.
/// </summary>
public sealed class RequestLimits(TimeProvider clock)
{
    /// <summary>Above this many keys, the keys with no call in the longest window are dropped, at most once an hour.</summary>
    private const int PruneAbove = 10_000;

    // The longest window of any limit: a key with no call in it is idle for every limit.
    private static readonly TimeSpan LongestWindow = TimeSpan.FromDays(1);
    private static readonly TimeSpan PruneInterval = TimeSpan.FromHours(1);

    private readonly Dictionary<string, Queue<DateTimeOffset>> _calls = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();
    private DateTimeOffset _lastPrune = DateTimeOffset.MinValue;

    /// <summary>
    /// Counts a call for <paramref name="key"/> and returns <see langword="null"/>, or, when the key
    /// already had <paramref name="limit"/> calls in the last <paramref name="window"/>, counts
    /// nothing and returns how long until the next call is allowed.
    /// </summary>
    public TimeSpan? TryCount(string key, int limit, TimeSpan window)
    {
        var now = clock.GetUtcNow();
        lock (_lock)
        {
            if (_calls.Count > PruneAbove && now - _lastPrune >= PruneInterval)
            {
                Prune(now);
            }

            if (!_calls.TryGetValue(key, out var calls))
            {
                calls = new Queue<DateTimeOffset>(limit);
                _calls[key] = calls;
            }

            while (calls.Count > 0 && calls.Peek() <= now - window)
            {
                calls.Dequeue();
            }

            if (calls.Count >= limit)
                return calls.Peek() + window - now;

            calls.Enqueue(now);
            return null;
        }
    }

    /// <summary>
    /// Returns <see langword="null"/> when <paramref name="key"/> has fewer than <paramref name="limit"/>
    /// calls in the last <paramref name="window"/>, else how long until the next call is allowed.
    /// Counts nothing.
    /// </summary>
    public TimeSpan? WaitFor(string key, int limit, TimeSpan window)
    {
        var now = clock.GetUtcNow();
        lock (_lock)
        {
            if (!_calls.TryGetValue(key, out var calls))
                return null;

            var inWindow = calls.Count(call => call > now - window);
            return inWindow >= limit ? calls.First(call => call > now - window) + window - now : null;
        }
    }

    // Keys with no call in the longest window (a day) are idle for every limit.
    private void Prune(DateTimeOffset now)
    {
        _lastPrune = now;
        foreach (var (key, calls) in _calls)
        {
            if (calls.Count == 0 || calls.Last() <= now - LongestWindow)
            {
                _calls.Remove(key);
            }
        }
    }
}

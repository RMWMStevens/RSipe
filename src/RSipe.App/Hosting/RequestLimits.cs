namespace RSipe.App.Hosting;

/// <summary>
/// Counts calls per key (a client address, or a member for the link import) in memory, over a sliding
/// window: at most <c>limit</c> calls in any <c>window</c>. A restart empties it, which is fine for hourly
/// limits. On <see cref="TimeProvider"/>, so a test can move the clock.
/// </summary>
public sealed class RequestLimits(TimeProvider clock)
{
    /// <summary>Above this many keys, the keys with no call left in their window are dropped, at most once a window.</summary>
    private const int PruneAbove = 10_000;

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
            if (_calls.Count > PruneAbove && now - _lastPrune >= window)
            {
                Prune(now, window);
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

    // Every limit here has a window of an hour, so a key with no call in the last window is idle.
    private void Prune(DateTimeOffset now, TimeSpan window)
    {
        _lastPrune = now;
        foreach (var (key, calls) in _calls)
        {
            if (calls.Count == 0 || calls.Last() <= now - window)
            {
                _calls.Remove(key);
            }
        }
    }
}

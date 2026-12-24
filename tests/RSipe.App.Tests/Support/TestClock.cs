namespace RSipe.App.Tests.Support;

/// <summary>
/// A clock that stands still until a test moves it. A timer made on it (a <see cref="Task.Delay"/> with this clock)
/// fires when a move passes its due time, so a test drives the waits of the code under test. One-shot timers only,
/// which is what <see cref="Task.Delay"/> uses. It also gives the elapsed time (<see cref="GetTimestamp"/>), so the
/// code under test measures on this clock too.
/// </summary>
public sealed class TestClock : TimeProvider
{
    private readonly Lock _lock = new();
    private DateTimeOffset _now = new(2026, 12, 8, 9, 0, 0, TimeSpan.Zero);
    private readonly List<TestTimer> _timers = [];

    public override DateTimeOffset GetUtcNow()
    {
        lock (_lock)
            return _now;
    }

    // Ticks as the timestamp unit, so GetElapsedTime gives the moved time exactly.
    public override long TimestampFrequency => TimeSpan.TicksPerSecond;

    public override long GetTimestamp() => GetUtcNow().Ticks;

    /// <summary>The timers waiting to fire. A test waits for one before it moves the clock, so a wait is never missed.</summary>
    public int PendingTimers
    {
        get
        {
            lock (_lock)
                return _timers.Count;
        }
    }

    public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
    {
        var timer = new TestTimer(this, callback, state);
        lock (_lock)
        {
            timer.Due = _now + dueTime;
            _timers.Add(timer);
        }

        return timer;
    }

    public void Advance(TimeSpan time)
    {
        List<TestTimer> due;
        lock (_lock)
        {
            _now += time;
            due = [.. _timers.Where(timer => timer.Due <= _now).OrderBy(timer => timer.Due)];
            foreach (var timer in due)
            {
                _timers.Remove(timer);
            }
        }

        // Outside the lock: a callback can make a new timer or move the clock itself.
        foreach (var timer in due)
        {
            timer.Fire();
        }
    }

    private void Forget(TestTimer timer)
    {
        lock (_lock)
        {
            _timers.Remove(timer);
        }
    }

    private DateTimeOffset Now
    {
        get
        {
            lock (_lock)
                return _now;
        }
    }

    private sealed class TestTimer(TestClock clock, TimerCallback callback, object? state) : ITimer
    {
        public DateTimeOffset Due { get; set; }

        public void Fire() => callback(state);

        public bool Change(TimeSpan dueTime, TimeSpan period)
        {
            Due = clock.Now + dueTime;
            return true;
        }

        public void Dispose() => clock.Forget(this);

        public ValueTask DisposeAsync()
        {
            Dispose();
            return ValueTask.CompletedTask;
        }
    }
}

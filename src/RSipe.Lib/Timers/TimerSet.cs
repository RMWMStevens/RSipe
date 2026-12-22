using RSipe.Lib.Recipes;

namespace RSipe.Lib.Timers;

/// <summary>
/// The timers of the app: at most one per recipe step, in the order they started. Every method takes
/// the time as a parameter, so a test can move the clock. Not thread safe: the app calls it from one thread.
/// </summary>
public sealed class TimerSet
{
    /// <summary>
    /// A running timer that ends within this time keeps the screen on, so the phone does not lock by
    /// itself. A longer timer would hold the screen for hours.
    /// </summary>
    public static readonly TimeSpan ScreenOnWithin = TimeSpan.FromMinutes(60);

    private readonly List<StepTimer> _timers = [];

    public TimerSet()
    {
    }

    /// <summary>Starts with these timers, such as the ones read from storage.</summary>
    public TimerSet(IEnumerable<StepTimer> timers) => _timers.AddRange(timers);

    public IReadOnlyList<StepTimer> Timers => _timers;

    public StepTimer? Find(TimerKey key) => _timers.Find(timer => timer.Key == key);

    /// <summary>
    /// Starts a timer for a step. Returns <see langword="false"/> when the step already has one, or
    /// when <paramref name="minutes"/> is below 1 or above the longest step duration.
    /// </summary>
    public bool Start(TimerKey key, string recipeName, int minutes, DateTimeOffset now)
    {
        if (minutes is < 1 or > RecipeRules.StepMinutesMax || Find(key) is not null)
            return false;

        _timers.Add(StepTimer.Start(key, recipeName, TimeSpan.FromMinutes(minutes), now));
        return true;
    }

    /// <summary>Pauses a running timer. Returns <see langword="true"/> when something changed.</summary>
    public bool Pause(TimerKey key, DateTimeOffset now) => Replace(key, timer => timer.Pause(now));

    /// <summary>Resumes a paused timer. Returns <see langword="true"/> when something changed.</summary>
    public bool Resume(TimerKey key, DateTimeOffset now) => Replace(key, timer => timer.Resume(now));

    /// <summary>Removes the timer of a step, in whatever state. Returns <see langword="true"/> when there was one.</summary>
    public bool Stop(TimerKey key) => _timers.RemoveAll(timer => timer.Key == key) > 0;

    /// <summary>
    /// Moves the step timers of the recipe <paramref name="recipeId"/> to <paramref name="newId"/>. Returns the keys they
    /// had; empty when the recipe has no timer.
    /// </summary>
    public IReadOnlyList<TimerKey> Rename(int recipeId, int newId)
    {
        var moved = new List<TimerKey>();
        for (var index = 0; index < _timers.Count; index++)
        {
            var timer = _timers[index];
            if (timer.Key.Barcode is null && timer.Key.RecipeId == recipeId)
            {
                moved.Add(timer.Key);
                _timers[index] = timer with { Key = timer.Key with { RecipeId = newId } };
            }
        }

        return moved;
    }

    /// <summary>
    /// Turns the running timers that reached their end into done ones, and returns the done timers that
    /// were not alerted yet, marking them as alerted. A timer that ended while the app was closed or
    /// hidden comes back here once, the first time the app looks.
    /// </summary>
    public IReadOnlyList<StepTimer> Settle(DateTimeOffset now)
    {
        var toAlert = new List<StepTimer>();
        for (var index = 0; index < _timers.Count; index++)
        {
            var timer = _timers[index].Settle(now);
            if (timer.State == TimerState.Done && !timer.Alerted)
            {
                timer = timer with { Alerted = true };
                toAlert.Add(timer);
            }

            _timers[index] = timer;
        }

        return toAlert;
    }

    /// <summary>Returns <see langword="true"/> when a running timer ends within <see cref="ScreenOnWithin"/>.</summary>
    public bool NeedsScreenOn(DateTimeOffset now) =>
        _timers.Any(timer => timer.State == TimerState.Running && timer.LeftAt(now) <= ScreenOnWithin);

    /// <summary>Returns <see langword="true"/> when a timer is counting down.</summary>
    public bool AnyRunning => _timers.Any(timer => timer.State == TimerState.Running);

    private bool Replace(TimerKey key, Func<StepTimer, StepTimer> change)
    {
        var index = _timers.FindIndex(timer => timer.Key == key);
        if (index < 0)
            return false;

        var changed = change(_timers[index]);
        if (changed == _timers[index])
            return false;

        _timers[index] = changed;
        return true;
    }
}

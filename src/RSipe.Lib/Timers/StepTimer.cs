namespace RSipe.Lib.Timers;

/// <summary>Where a timer is: counting down, paused, or at zero.</summary>
public enum TimerState
{
    Running,
    Paused,
    Done,
}

/// <summary>The step a timer belongs to: a recipe and the step's number on the recipe page.</summary>
public readonly record struct TimerKey(int RecipeId, int Step);

/// <summary>
/// A timer of one recipe step. The time left comes from <see cref="EndsAt"/> and the clock, never from
/// counted ticks, so it stays right when the app was hidden or the browser slowed its timers.
/// </summary>
/// <param name="Key">The step the timer belongs to.</param>
/// <param name="RecipeName">The recipe's name when the timer started, for the timers bar.</param>
/// <param name="Length">The step's duration.</param>
/// <param name="State">Running, paused or done.</param>
/// <param name="EndsAt">When it ends (running) or ended (done). Not used while paused.</param>
/// <param name="Left">The time left while paused. Not used otherwise.</param>
/// <param name="Alerted">For a done timer: the app has sounded the alert for it.</param>
public sealed record StepTimer(
    TimerKey Key,
    string RecipeName,
    TimeSpan Length,
    TimerState State,
    DateTimeOffset EndsAt,
    TimeSpan Left,
    bool Alerted)
{
    /// <summary>Returns a running timer that ends <paramref name="length"/> after <paramref name="now"/>.</summary>
    public static StepTimer Start(TimerKey key, string recipeName, TimeSpan length, DateTimeOffset now) =>
        new(key, recipeName, length, TimerState.Running, now + length, TimeSpan.Zero, false);

    /// <summary>Returns the time left at <paramref name="now"/>, never below zero.</summary>
    public TimeSpan LeftAt(DateTimeOffset now) => State switch
    {
        TimerState.Running => EndsAt > now ? EndsAt - now : TimeSpan.Zero,
        TimerState.Paused => Left,
        _ => TimeSpan.Zero,
    };

    /// <summary>Returns how long ago a done timer ended, never below zero.</summary>
    public TimeSpan EndedAgo(DateTimeOffset now) => now > EndsAt ? now - EndsAt : TimeSpan.Zero;

    /// <summary>Returns a running timer as paused with its time left; any other timer as it is.</summary>
    public StepTimer Pause(DateTimeOffset now) =>
        State == TimerState.Running && EndsAt > now
            ? this with { State = TimerState.Paused, EndsAt = DateTimeOffset.UnixEpoch, Left = EndsAt - now }
            : this;

    /// <summary>Returns a paused timer as running again; any other timer as it is.</summary>
    public StepTimer Resume(DateTimeOffset now) =>
        State == TimerState.Paused ? this with { State = TimerState.Running, EndsAt = now + Left, Left = TimeSpan.Zero } : this;

    /// <summary>Returns a running timer that has reached its end as done; any other timer as it is.</summary>
    public StepTimer Settle(DateTimeOffset now) =>
        State == TimerState.Running && EndsAt <= now ? this with { State = TimerState.Done } : this;
}

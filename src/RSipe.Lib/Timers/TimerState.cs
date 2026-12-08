namespace RSipe.Lib.Timers;

/// <summary>Where a timer is: counting down, paused, or at zero.</summary>
public enum TimerState
{
    Running,
    Paused,
    Done,
}

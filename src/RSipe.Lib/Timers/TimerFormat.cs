using System.Globalization;

namespace RSipe.Lib.Timers;

/// <summary>How long ago a timer ended, in the unit the screen shows.</summary>
public enum AgoUnit
{
    JustNow,
    Minutes,
    Hours,
}

/// <summary>The time words of the timers, the same in Dutch and English.</summary>
public static class TimerFormat
{
    /// <summary>
    /// Returns the time left as <c>m:ss</c>, or <c>h:mm:ss</c> from an hour. A part of a second counts as
    /// a whole one, so the display only shows 0:00 once the timer is done.
    /// </summary>
    public static string Countdown(TimeSpan left)
    {
        var seconds = (long)Math.Ceiling(Math.Max(0, left.TotalSeconds));
        var hours = seconds / 3600;
        var minutes = seconds % 3600 / 60;
        var rest = seconds % 60;
        return hours > 0
            ? string.Create(CultureInfo.InvariantCulture, $"{hours}:{minutes:00}:{rest:00}")
            : string.Create(CultureInfo.InvariantCulture, $"{minutes}:{rest:00}");
    }

    /// <summary>
    /// Returns how long ago something ended as a unit and a whole number: under a minute is
    /// <see cref="AgoUnit.JustNow"/>, under an hour minutes, then hours.
    /// </summary>
    public static (AgoUnit Unit, int Amount) Ago(TimeSpan ago)
    {
        var minutes = (int)Math.Max(0, ago.TotalMinutes);
        return minutes switch
        {
            < 1 => (AgoUnit.JustNow, 0),
            < 60 => (AgoUnit.Minutes, minutes),
            _ => (AgoUnit.Hours, minutes / 60),
        };
    }
}

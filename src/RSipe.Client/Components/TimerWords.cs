using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Lib.Timers;

namespace RSipe.Client.Components;

/// <summary>The words the step timers share between a step and the timers bar.</summary>
public static class TimerWords
{
    /// <summary>"Done", or "Done, 5 min ago" when it ended a minute or more ago.</summary>
    public static string Done(IStringLocalizer<Strings> text, TimeSpan endedAgo) => TimerFormat.Ago(endedAgo) switch
    {
        (AgoUnit.Minutes, var minutes) => text["TimerDoneMinutesAgo", minutes],
        (AgoUnit.Hours, var hours) => text["TimerDoneHoursAgo", hours],
        _ => text["TimerDone"],
    };
}

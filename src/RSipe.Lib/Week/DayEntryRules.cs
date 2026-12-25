using RSipe.Lib.AtHome;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Week;

/// <summary>The limits of a ready-to-eat item and a note on a day, for the server and the client.</summary>
public static class DayEntryRules
{
    /// <summary>At most this many entries in one plan, past ones included until the sweep deletes them.</summary>
    public const int PlanMax = WeekRules.PlanMax;

    /// <summary>The most characters a note holds, as a ready-to-eat item's name.</summary>
    public const int TextMax = AtHomeRules.NameMax;

    /// <summary>Returns the rule a note's text breaks, or <see langword="null"/>: the rule of a ready-to-eat item's name.</summary>
    public static RuleError? TextProblem(string? text) => GroupRules.CheckName(text) is { } error ? error with { Field = "text" } : null;

    /// <summary>Returns true when <paramref name="day"/> may be planned on: within <see cref="WeekRules.WindowDays"/> of <paramref name="today"/>.</summary>
    public static bool AllowsDay(DateOnly day, DateOnly today) => Math.Abs(day.DayNumber - today.DayNumber) <= WeekRules.WindowDays;

    /// <summary>Returns true when an item planned on <paramref name="day"/> shows "Eaten": on that day and the 6 after it.</summary>
    public static bool ShowsEaten(DateOnly day, DateOnly today) => day <= today && day >= CookedRules.EarliestPick(today);
}

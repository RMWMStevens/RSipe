namespace RSipe.Lib.Week;

/// <summary>How a meal shows on a day.</summary>
public enum WeekEntryKind
{
    /// <summary>The meal is cooked on this day.</summary>
    Cooked,

    /// <summary>The meal is eaten from the fridge: day 2 or 3 of the meal.</summary>
    Leftover,

    /// <summary>The meal is eaten from the freezer: day 4 or later.</summary>
    FromFreezer,
}

/// <summary>A meal on a day of the week page.</summary>
public sealed record WeekEntry(WeekMeal Meal, WeekEntryKind Kind);

/// <summary>What a day of the week page lists.</summary>
public static class WeekDays
{
    /// <summary>
    /// Returns the meals that cover <paramref name="day"/>: first the ones cooked that day, then leftovers from the fridge,
    /// then food from the freezer; within a kind, the oldest meal first.
    /// </summary>
    public static IReadOnlyList<WeekEntry> On(IEnumerable<WeekMeal> meals, DateOnly day) =>
        [.. meals
            .Where(meal => meal.Covers(day))
            .Select(meal => new WeekEntry(meal, KindOn(meal, day)))
            .OrderBy(entry => entry.Kind)
            .ThenBy(entry => entry.Meal.Id)];

    /// <summary>
    /// Returns how many days after <paramref name="today"/> the week that holds <paramref name="day"/> starts, with weeks
    /// of 7 days counted from today: 0, 7, 14, and -7 for the days before today.
    /// </summary>
    public static int WeekShift(DateOnly today, DateOnly day) =>
        (int)Math.Floor((day.DayNumber - today.DayNumber) / (double)WeekRules.DaysMax) * WeekRules.DaysMax;

    private static WeekEntryKind KindOn(WeekMeal meal, DateOnly day) =>
        day == meal.Day ? WeekEntryKind.Cooked : WeekFreeze.IsFromFreezer(meal, day) ? WeekEntryKind.FromFreezer : WeekEntryKind.Leftover;
}

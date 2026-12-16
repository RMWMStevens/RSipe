namespace RSipe.Lib.Week;

/// <summary>
/// The freeze rule. The cooking day is day 1. Days 1 to 3 are eaten from the fridge; the part for day 4 and later is
/// frozen on the cooking day, and eaten from the freezer on its own day (fridge leftovers keep 2 days: Voedingscentrum).
/// </summary>
public static class WeekFreeze
{
    /// <summary>The days a meal is eaten from the fridge, the cooking day included.</summary>
    public const int FridgeDays = 3;

    /// <summary>The days that are frozen on the cooking day: day 4 up to the last day. Empty for a meal of 3 days or less.</summary>
    public static IReadOnlyList<DateOnly> FrozenDays(WeekMeal meal) =>
        [.. Enumerable.Range(FridgeDays, Math.Max(0, meal.Days - FridgeDays)).Select(offset => meal.Day.AddDays(offset))];

    /// <summary>True when the part of the meal for <paramref name="day"/> comes from the freezer.</summary>
    public static bool IsFromFreezer(WeekMeal meal, DateOnly day) =>
        meal.Covers(day) && day.DayNumber - meal.Day.DayNumber >= FridgeDays;

    /// <summary>The portions frozen on the cooking day, for a recipe counted in people: the people of the meal, per frozen day.</summary>
    public static int FrozenPortions(WeekMeal meal) => meal.People * FrozenDays(meal).Count;
}

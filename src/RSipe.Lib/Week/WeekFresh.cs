namespace RSipe.Lib.Week;

/// <summary>An ingredient line of a recipe as the freshness rule reads it: the catalogue id, the name in the language shown, and the days fresh.</summary>
public sealed record FreshLine(int IngredientId, string Name, int? DaysFresh);

/// <summary>One ingredient of a meal that is no longer fresh on the cooking day, with the latest day to buy it on.</summary>
public sealed record FreshWarning(int IngredientId, string IngredientName, DateOnly LatestBuyingDay);

/// <summary>
/// The freshness warning. A meal cooked on day d warns for each distinct ingredient with days fresh set when d is
/// more than that many days after the buying day, so the item would be old by the cooking day. The buying day is
/// the last shopping day on or before the cooking day; without shopping days it is today, and the warning shows
/// only on the week that holds today. An ingredient ticked "from the freezer" on the meal never warns, and a
/// recipe that is not available never warns.
/// </summary>
public static class WeekFresh
{
    /// <summary>
    /// Returns the warnings of one meal, ordered by ingredient name. <paramref name="lines"/> is null for a recipe
    /// that is not available. <paramref name="weekFrom"/> is the first day of the week the page shows.
    /// </summary>
    public static IReadOnlyList<FreshWarning> ForMeal(WeekMeal meal, IReadOnlyList<FreshLine>? lines, ShoppingDays shopping, DateOnly today, DateOnly weekFrom)
    {
        if (lines is null || lines.Count == 0)
        {
            return [];
        }

        DateOnly buying;
        if ((shopping & WeekTrips.All) != 0)
        {
            buying = BuyingDay(meal.Day, shopping);
        }
        else
        {
            if (today < weekFrom || today >= weekFrom.AddDays(WeekRules.DaysMax))
            {
                return [];
            }

            buying = today;
        }

        var span = meal.Day.DayNumber - buying.DayNumber;
        var warnings = new List<FreshWarning>();
        foreach (var line in lines.OrderBy(line => line.Name, StringComparer.OrdinalIgnoreCase))
        {
            if (line.DaysFresh is not { } days || span <= days || meal.FrozenIngredientIds.Contains(line.IngredientId))
                continue;
            if (warnings.Any(warning => warning.IngredientId == line.IngredientId))
                continue;

            warnings.Add(new FreshWarning(line.IngredientId, line.Name, meal.Day.AddDays(-days)));
        }

        return warnings;
    }

    // The last shopping day on or before the day. Weekdays repeat every week, so one is always within 6 days back.
    private static DateOnly BuyingDay(DateOnly day, ShoppingDays shopping)
    {
        for (var offset = 0; offset < 7; offset++)
        {
            var candidate = day.AddDays(-offset);
            if ((shopping & WeekTrips.Of(candidate.DayOfWeek)) != 0)
            {
                return candidate;
            }
        }

        return day;
    }
}

using RSipe.Lib.Recipes;

namespace RSipe.Lib.Week;

/// <summary>The limits of a meal, for the server's check and the client's form.</summary>
public static class WeekRules
{
    public const int DaysMax = 7;
    public const int PeopleMax = 50;

    /// <summary>
    /// At most this many meals in one plan, past meals included until the sweep deletes them, so a plan cannot grow
    /// without end. Three meals a day for a year is 1,095.
    /// </summary>
    public const int PlanMax = 2000;

    /// <summary>A meal is cooked at most this many days before or after today.</summary>
    public const int WindowDays = 400;

    /// <summary>The longest range one list call covers.</summary>
    public const int RangeMax = 62;

    /// <summary>
    /// Returns the name of the first field of <paramref name="request"/> that breaks a rule (<c>days</c>, <c>people</c>,
    /// <c>servings</c>, <c>frozen</c> or <c>day</c>), or <see langword="null"/> when it is fine. <paramref name="today"/> is the server's day.
    /// </summary>
    public static string? Problem(WeekMealRequest request, DateOnly today)
    {
        if (request.FrozenIngredientIds is null)
        {
            return "frozen";
        }

        if (request.Guests is { IsValid: false })
        {
            return "guests";
        }

        if (request.Days is < 1 or > DaysMax)
        {
            return "days";
        }

        if (request.People is < 1 or > PeopleMax)
        {
            return "people";
        }

        if (!ServingRules.IsStorable(request.Servings))
        {
            return "servings";
        }

        return Math.Abs(request.Day.DayNumber - today.DayNumber) > WindowDays ? "day" : null;
    }
}

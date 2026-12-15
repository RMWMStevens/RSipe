using System.Globalization;

namespace RSipe.Lib.Week;

/// <summary>The paths of the week plan API, for the server and the client.</summary>
public static class WeekPaths
{
    public const string Meals = "/api/v1/week/meals";

    public static string Meal(int id) => $"{Meals}/{id}";

    /// <summary>The meals that cover a day from <paramref name="from"/> to <paramref name="to"/>, of a group's plan or, with no group, the caller's own.</summary>
    public static string Range(int? groupId, DateOnly from, DateOnly to)
    {
        var range = $"{Meals}?from={Iso(from)}&to={Iso(to)}";
        return groupId is { } group ? $"{range}&groupId={group}" : range;
    }

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

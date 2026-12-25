using System.Globalization;

namespace RSipe.Lib.Week;

/// <summary>The paths of the ready-to-eat items and notes on a day, for the server and the client.</summary>
public static class DayEntryPaths
{
    public const string Entries = "/api/v1/week/entries";

    /// <summary>The ready-to-eat items of the caller's At home list that are not all planned.</summary>
    public const string Ready = "/api/v1/week/ready";

    public static string Entry(int id) => $"{Entries}/{id}";

    /// <summary>POST takes the item off At home, DELETE puts back what that took.</summary>
    public static string Eaten(int id) => $"{Entries}/{id}/eaten";

    /// <summary>Puts back an entry that was just removed.</summary>
    public static string Restore(int id) => $"{Entries}/{id}/restore";

    /// <summary>The entries of a group's plan or, with no group, the caller's own, from one day to another.</summary>
    public static string Range(int? groupId, DateOnly from, DateOnly to)
    {
        var range = $"{Entries}?from={Iso(from)}&to={Iso(to)}";
        return groupId is { } group ? $"{range}&groupId={group}" : range;
    }

    private static string Iso(DateOnly day) => day.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
}

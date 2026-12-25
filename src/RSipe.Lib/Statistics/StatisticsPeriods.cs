namespace RSipe.Lib.Statistics;

/// <summary>
/// The months and weeks the statistics count in: the last 12 of each, oldest first, the running one last. A week
/// starts on Monday. The server counts with them and the client names them, from the same day.
/// </summary>
public static class StatisticsPeriods
{
    public const int Count = 12;

    /// <summary>Returns the first days of the months.</summary>
    public static DateOnly[] Months(DateOnly today)
    {
        var running = new DateOnly(today.Year, today.Month, 1);
        return [.. Enumerable.Range(0, Count).Select(index => running.AddMonths(index - Count + 1))];
    }

    /// <summary>Returns the Mondays of the weeks.</summary>
    public static DateOnly[] Weeks(DateOnly today)
    {
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        return [.. Enumerable.Range(0, Count).Select(index => monday.AddDays(7 * (index - Count + 1)))];
    }

    /// <summary>Returns the place of the day's month in <paramref name="months"/>, or -1 when it is not one of them.</summary>
    public static int MonthOf(DateOnly[] months, DateOnly day)
    {
        var index = (day.Year - months[0].Year) * 12 + day.Month - months[0].Month;
        return index >= 0 && index < months.Length ? index : -1;
    }

    /// <summary>Returns the place of the day's week in <paramref name="weeks"/>, or -1 when it is not one of them.</summary>
    public static int WeekOf(DateOnly[] weeks, DateOnly day)
    {
        var days = day.DayNumber - weeks[0].DayNumber;
        return days >= 0 && days < 7 * weeks.Length ? days / 7 : -1;
    }
}

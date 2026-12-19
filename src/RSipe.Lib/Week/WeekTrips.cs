namespace RSipe.Lib.Week;

/// <summary>A shopping trip, or the part of it from the first day shown: the days <see cref="From"/> to <see cref="To"/>.</summary>
public sealed record WeekTrip(DateOnly From, DateOnly To);

/// <summary>
/// The shopping trips of a plan. A trip runs from a shopping day up to the day before the next shopping day.
/// </summary>
public static class WeekTrips
{
    /// <summary>Every day of the week: a set with any other bit is not valid.</summary>
    public const ShoppingDays All = (ShoppingDays)0x7F;

    /// <summary>The days from Monday to Sunday.</summary>
    public static IReadOnlyList<DayOfWeek> MondayFirst { get; } =
        [DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday, DayOfWeek.Saturday, DayOfWeek.Sunday];

    /// <summary>The set that holds <paramref name="day"/> alone.</summary>
    public static ShoppingDays Of(DayOfWeek day) => (ShoppingDays)(1 << (((int)day + 6) % 7));

    internal static bool IsShoppingDay(ShoppingDays shopping, DateOnly day) => (shopping & Of(day.DayOfWeek)) != 0;

    /// <summary>
    /// Returns the trips that cover a day from <paramref name="from"/> to <paramref name="to"/>, in order; empty without
    /// shopping days. A trip that started before <paramref name="from"/> begins at <paramref name="from"/>. The last trip
    /// keeps its days after <paramref name="to"/>, at most 6 of them.
    /// </summary>
    public static IReadOnlyList<WeekTrip> Covering(ShoppingDays shopping, DateOnly from, DateOnly to)
    {
        if ((shopping & All) == 0)
        {
            return [];
        }

        var trips = new List<WeekTrip>();
        for (var start = from; start <= to;)
        {
            var next = start.AddDays(1);
            while (!IsShoppingDay(shopping, next))
            {
                next = next.AddDays(1);
            }

            trips.Add(new WeekTrip(start, next.AddDays(-1)));
            start = next;
        }

        return trips;
    }

    /// <summary>
    /// Returns the place in <paramref name="trips"/> of the trip to pick first: the first that starts on a shopping day, so
    /// one that was already under way is passed over. 0 when there is none.
    /// </summary>
    public static int First(ShoppingDays shopping, IReadOnlyList<WeekTrip> trips)
    {
        for (var index = 0; index < trips.Count; index++)
        {
            if (IsShoppingDay(shopping, trips[index].From))
            {
                return index;
            }
        }

        return 0;
    }
}

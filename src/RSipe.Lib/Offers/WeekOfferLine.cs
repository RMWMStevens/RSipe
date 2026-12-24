using RSipe.Lib.Week;

namespace RSipe.Lib.Offers;

/// <summary>Which of the week plan's three offer-line texts applies.</summary>
public enum WeekOfferLineCase
{
    /// <summary>The first shopping day is on or before the day the offers end: shop on that day.</summary>
    BestDay,

    /// <summary>The first shopping day comes after the day the offers end: they may differ by then.</summary>
    TooLate,

    /// <summary>No shopping days are set: shop by the day the offers end.</summary>
    NoDays,
}

/// <summary>
/// The week plan's offer line (R19): the first shopping day from today, and which of the three texts applies.
/// The server gives the day the offers end (E); the client adds the plan's shopping days and today's date.
/// </summary>
public static class WeekOfferLine
{
    /// <summary>
    /// The plan's first shopping day from <paramref name="today"/> (today itself when it is a shopping day), or null
    /// when no shopping days are set. With valid bits a shopping day always falls within the next 7 days.
    /// </summary>
    public static DateOnly? FirstShoppingDay(ShoppingDays days, DateOnly today)
    {
        if ((days & WeekTrips.All) == 0)
        {
            return null;
        }

        for (var offset = 0; offset < WeekRules.DaysMax; offset++)
        {
            var day = today.AddDays(offset);
            if ((days & WeekTrips.Of(day.DayOfWeek)) != 0)
            {
                return day;
            }
        }

        return null;
    }

    /// <summary>
    /// Which text the line shows: <see cref="WeekOfferLineCase.BestDay"/> when the first shopping day is on or before
    /// <paramref name="endsOn"/>, <see cref="WeekOfferLineCase.TooLate"/> when it is after, <see cref="WeekOfferLineCase.NoDays"/>
    /// when there are no shopping days. Null when <paramref name="endsOn"/> is null: no offer ends, so no text names a day.
    /// </summary>
    public static WeekOfferLineCase? Case(DateOnly? endsOn, DateOnly? firstShoppingDay) =>
        endsOn is null ? null
        : firstShoppingDay is null ? WeekOfferLineCase.NoDays
        : firstShoppingDay <= endsOn ? WeekOfferLineCase.BestDay
        : WeekOfferLineCase.TooLate;
}

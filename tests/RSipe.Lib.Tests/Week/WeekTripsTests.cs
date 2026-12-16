using RSipe.Lib.Week;
using static RSipe.Lib.Tests.Week.WeekKit;

namespace RSipe.Lib.Tests.Week;

public sealed class WeekTripsTests
{
    // Days from Monday 14 December 2026: 0 is Monday, 2 is Wednesday, 5 is Saturday.
    private static DateOnly Day(int offset) => Monday.AddDays(offset);

    private static WeekTrip Trip(int from, int to) => new(Day(from), Day(to));

    private static IReadOnlyList<WeekTrip> Week(ShoppingDays shopping, int from = 0) => WeekTrips.Covering(shopping, Day(from), Day(from + 6));

    [Theory]
    [InlineData(DayOfWeek.Monday, ShoppingDays.Monday)]
    [InlineData(DayOfWeek.Wednesday, ShoppingDays.Wednesday)]
    [InlineData(DayOfWeek.Saturday, ShoppingDays.Saturday)]
    [InlineData(DayOfWeek.Sunday, ShoppingDays.Sunday)]
    public void Of_AWeekday_IsItsFlag(DayOfWeek day, ShoppingDays flag) => Assert.Equal(flag, WeekTrips.Of(day));

    [Fact]
    public void MondayFirst_AndAll_HoldEveryDayOnce() =>
        Assert.Equal(WeekTrips.All, WeekTrips.MondayFirst.Aggregate(ShoppingDays.None, (set, day) => set | WeekTrips.Of(day)));

    [Fact]
    public void NoShoppingDays_GiveNoTrips() => Assert.Empty(Week(ShoppingDays.None));

    [Fact]
    public void OneShoppingDay_OnTheFirstDayShown_IsOneTripOfSevenDays() =>
        Assert.Equal([Trip(0, 6)], Week(ShoppingDays.Monday));

    [Fact]
    public void OneShoppingDay_Later_KeepsTheRunningTripAndAddsTheTripPastTheView() =>
        Assert.Equal([Trip(0, 4), Trip(5, 11)], Week(ShoppingDays.Saturday));

    [Fact]
    public void TwoShoppingDays_SplitTheViewAtEachDay() =>
        Assert.Equal([Trip(0, 1), Trip(2, 4), Trip(5, 8)], Week(ShoppingDays.Wednesday | ShoppingDays.Saturday));

    [Fact]
    public void TheDaysShownLater_GiveTheTripsOfThoseDays() =>
        Assert.Equal([Trip(7, 8), Trip(9, 11), Trip(12, 15)], Week(ShoppingDays.Wednesday | ShoppingDays.Saturday, from: 7));

    [Fact]
    public void TheDaysShownEarlier_GiveTheTripsOfThoseDays() =>
        Assert.Equal([Trip(-7, -6), Trip(-5, -3), Trip(-2, 1)], Week(ShoppingDays.Wednesday | ShoppingDays.Saturday, from: -7));

    [Fact]
    public void EveryDayAShoppingDay_IsSevenTripsOfOneDay() =>
        Assert.Equal([.. Enumerable.Range(0, 7).Select(offset => Trip(offset, offset))], Week(WeekTrips.All));

    [Fact]
    public void First_PassesOverATripThatStartedBeforeTheDaysShown()
    {
        const ShoppingDays WedAndSat = ShoppingDays.Wednesday | ShoppingDays.Saturday;

        Assert.Equal(1, WeekTrips.First(WedAndSat, Week(WedAndSat)));
        Assert.Equal(0, WeekTrips.First(WedAndSat, Week(WedAndSat, from: 2)));
    }

    [Fact]
    public void First_WithOneShoppingDayLaterThisWeek_IsTheTripFromThatDay()
    {
        var trips = Week(ShoppingDays.Saturday);

        Assert.Equal(Day(5), trips[WeekTrips.First(ShoppingDays.Saturday, trips)].From);
    }
}

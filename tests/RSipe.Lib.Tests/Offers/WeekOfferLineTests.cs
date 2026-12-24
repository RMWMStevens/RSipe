using RSipe.Lib.Offers;
using RSipe.Lib.Week;

namespace RSipe.Lib.Tests.Offers;

public sealed class WeekOfferLineTests
{
    // 2026-12-23 is a Wednesday; 2026-12-26 a Saturday; 2026-12-27 a Sunday; 2026-12-28 a Monday.
    private static readonly DateOnly Today = new(2026, 12, 23);
    private static readonly DateOnly Saturday = new(2026, 12, 26);
    private static readonly DateOnly Sunday = new(2026, 12, 27);
    private static readonly DateOnly Monday = new(2026, 12, 28);

    [Fact]
    public void FirstShoppingDay_NoDaysSet_IsNull()
    {
        Assert.Null(WeekOfferLine.FirstShoppingDay(ShoppingDays.None, Today));
    }

    [Fact]
    public void FirstShoppingDay_TodayIsAShoppingDay_IsToday()
    {
        Assert.Equal(Today, WeekOfferLine.FirstShoppingDay(ShoppingDays.Wednesday, Today));
    }

    [Fact]
    public void FirstShoppingDay_LaterInTheWeek_IsThatDay()
    {
        Assert.Equal(Saturday, WeekOfferLine.FirstShoppingDay(ShoppingDays.Saturday, Today));
        Assert.Equal(Saturday, WeekOfferLine.FirstShoppingDay(ShoppingDays.Saturday | ShoppingDays.Monday, Today));
    }

    [Fact]
    public void FirstShoppingDay_EarlierInTheWeek_WrapsToNextWeek()
    {
        // Today is Wednesday; a Monday shopping day is next Monday, not the past one.
        Assert.Equal(Monday, WeekOfferLine.FirstShoppingDay(ShoppingDays.Monday, Today));
    }

    [Fact]
    public void Case_NoEndDate_IsNull()
    {
        Assert.Null(WeekOfferLine.Case(null, Saturday));
        Assert.Null(WeekOfferLine.Case(null, null));
    }

    [Fact]
    public void Case_ShoppingDayOnOrBeforeTheEnd_IsBestDay()
    {
        Assert.Equal(WeekOfferLineCase.BestDay, WeekOfferLine.Case(Sunday, Saturday));
        Assert.Equal(WeekOfferLineCase.BestDay, WeekOfferLine.Case(Sunday, Sunday));
    }

    [Fact]
    public void Case_ShoppingDayAfterTheEnd_IsTooLate()
    {
        Assert.Equal(WeekOfferLineCase.TooLate, WeekOfferLine.Case(Sunday, Monday));
    }

    [Fact]
    public void Case_NoShoppingDays_IsNoDays()
    {
        Assert.Equal(WeekOfferLineCase.NoDays, WeekOfferLine.Case(Sunday, null));
    }
}

using RSipe.Lib.Week;
using static RSipe.Lib.Tests.Week.WeekKit;

namespace RSipe.Lib.Tests.Week;

public sealed class WeekFreezeTests
{
    [Theory]
    [InlineData(1, 0)]
    [InlineData(3, 0)]
    [InlineData(4, 1)]
    [InlineData(7, 4)]
    public void FrozenDays_CountsTheDaysFromTheFourthOn(int days, int expected)
    {
        Assert.Equal(expected, WeekFreeze.FrozenDays(Meal(1, 1, Monday, days)).Count);
    }

    [Fact]
    public void FrozenDays_AMealOf4Days_FreezesOnlyTheFourthDay()
    {
        Assert.Equal([Monday.AddDays(3)], WeekFreeze.FrozenDays(Meal(1, 1, Monday, 4)));
    }

    [Fact]
    public void FrozenDays_AMealCrossingAWeekEdge_KeepsRunningIntoTheNextWeek()
    {
        var thursday = Monday.AddDays(3);

        Assert.Equal([Monday.AddDays(6), Monday.AddDays(7), Monday.AddDays(8), Monday.AddDays(9)], WeekFreeze.FrozenDays(Meal(1, 1, thursday, 7)));
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(1, false)]
    [InlineData(2, false)]
    [InlineData(3, true)]
    [InlineData(5, true)]
    public void IsFromFreezer_IsTrueFromTheFourthDay(int offset, bool expected)
    {
        Assert.Equal(expected, WeekFreeze.IsFromFreezer(Meal(1, 1, Monday, 6), Monday.AddDays(offset)));
    }

    [Fact]
    public void IsFromFreezer_ADayOutsideTheMeal_IsFalse()
    {
        var meal = Meal(1, 1, Monday, 5);

        Assert.False(WeekFreeze.IsFromFreezer(meal, Monday.AddDays(5)));
        Assert.False(WeekFreeze.IsFromFreezer(meal, Monday.AddDays(-1)));
    }

    [Fact]
    public void FrozenPortions_IsThePeoplePerFrozenDay()
    {
        Assert.Equal(8, WeekFreeze.FrozenPortions(Meal(1, 1, Monday, 5, people: 4)));
        Assert.Equal(0, WeekFreeze.FrozenPortions(Meal(1, 1, Monday, 3, people: 4)));
    }
}

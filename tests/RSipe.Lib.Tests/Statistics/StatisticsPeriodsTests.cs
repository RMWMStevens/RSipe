using RSipe.Lib.Statistics;

namespace RSipe.Lib.Tests.Statistics;

public sealed class StatisticsPeriodsTests
{
    [Fact]
    public void Months_AreTheLast12_TheRunningOneLast_AlsoOverNewYear()
    {
        var months = StatisticsPeriods.Months(new DateOnly(2027, 1, 2));

        Assert.Equal(12, months.Length);
        Assert.Equal(new DateOnly(2026, 2, 1), months[0]);
        Assert.Equal(new DateOnly(2027, 1, 1), months[^1]);
        Assert.Equal(-1, StatisticsPeriods.MonthOf(months, new DateOnly(2026, 1, 31)));
        Assert.Equal(0, StatisticsPeriods.MonthOf(months, new DateOnly(2026, 2, 1)));
        Assert.Equal(10, StatisticsPeriods.MonthOf(months, new DateOnly(2026, 12, 31)));
        Assert.Equal(11, StatisticsPeriods.MonthOf(months, new DateOnly(2027, 1, 31)));
        Assert.Equal(-1, StatisticsPeriods.MonthOf(months, new DateOnly(2027, 2, 1)));
    }

    // Friday 1 January 2027: the running week started on Monday 28 December.
    [Fact]
    public void Weeks_StartOnMonday_AlsoOverNewYear()
    {
        var weeks = StatisticsPeriods.Weeks(new DateOnly(2027, 1, 1));

        Assert.Equal(12, weeks.Length);
        Assert.Equal(new DateOnly(2026, 10, 12), weeks[0]);
        Assert.Equal(new DateOnly(2026, 12, 28), weeks[^1]);
        Assert.Equal(-1, StatisticsPeriods.WeekOf(weeks, new DateOnly(2026, 10, 11)));
        Assert.Equal(0, StatisticsPeriods.WeekOf(weeks, new DateOnly(2026, 10, 12)));
        Assert.Equal(10, StatisticsPeriods.WeekOf(weeks, new DateOnly(2026, 12, 27)));
        Assert.Equal(11, StatisticsPeriods.WeekOf(weeks, new DateOnly(2027, 1, 3)));
        Assert.Equal(-1, StatisticsPeriods.WeekOf(weeks, new DateOnly(2027, 1, 4)));
    }

    [Theory]
    [InlineData(28)]
    [InlineData(31)]
    public void Weeks_OnMondayAndSunday_KeepTheRunningWeek(int day)
    {
        var date = new DateOnly(2026, 12, day);

        Assert.Equal(new DateOnly(2026, 12, 28), StatisticsPeriods.Weeks(date)[^1]);
    }
}

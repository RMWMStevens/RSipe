using RSipe.Lib.Offers;

namespace RSipe.Lib.Tests.Offers;

public sealed class OfferFreshnessTests
{
    private static readonly DateTime Noon = new(2026, 12, 23, 12, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void IsYoung_LessThan24HoursOld_IsYoung()
    {
        Assert.True(OfferFreshness.IsYoung(Noon.AddHours(-23), Noon));
        Assert.True(OfferFreshness.IsYoung(Noon.AddMinutes(-1), Noon));
    }

    [Fact]
    public void IsYoung_24HoursOldOrMore_IsNotYoung()
    {
        Assert.False(OfferFreshness.IsYoung(Noon.AddHours(-24), Noon));
        Assert.False(OfferFreshness.IsYoung(Noon.AddDays(-2), Noon));
    }

    [Fact]
    public void RunsOn_TodayInsideTheDates_Runs()
    {
        Assert.True(OfferFreshness.RunsOn(new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 27), new DateOnly(2026, 12, 23)));
        Assert.True(OfferFreshness.RunsOn(new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 27), new DateOnly(2026, 12, 23)));
        Assert.True(OfferFreshness.RunsOn(new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 23)));
    }

    [Fact]
    public void RunsOn_AroundMidnight_TheDateDecides()
    {
        // The last day includes the whole day; the day after it does not.
        Assert.True(OfferFreshness.RunsOn(new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 23)));
        Assert.False(OfferFreshness.RunsOn(new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 23), new DateOnly(2026, 12, 24)));
        Assert.False(OfferFreshness.RunsOn(new DateOnly(2026, 12, 24), new DateOnly(2026, 12, 27), new DateOnly(2026, 12, 23)));
    }

    [Fact]
    public void RunsOn_NoEndDate_RunsUntilTheChainIsFetchedAgain()
    {
        Assert.True(OfferFreshness.RunsOn(new DateOnly(2026, 12, 21), null, new DateOnly(2026, 12, 23)));
    }

    [Fact]
    public void RunsOn_NoFirstDay_NeverRuns()
    {
        Assert.False(OfferFreshness.RunsOn(null, new DateOnly(2026, 12, 27), new DateOnly(2026, 12, 23)));
    }
}

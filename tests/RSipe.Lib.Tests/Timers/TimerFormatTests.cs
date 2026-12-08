using RSipe.Lib.Timers;

namespace RSipe.Lib.Tests.Timers;

public sealed class TimerFormatTests
{
    [Theory]
    [InlineData(0, "0:00")]
    [InlineData(-3, "0:00")]
    [InlineData(5, "0:05")]
    [InlineData(59, "0:59")]
    [InlineData(60, "1:00")]
    [InlineData(462, "7:42")]
    [InlineData(3599, "59:59")]
    [InlineData(3600, "1:00:00")]
    [InlineData(3661, "1:01:01")]
    [InlineData(86400, "24:00:00")]
    public void Countdown_ShowsMinutesAndSeconds_HoursFromAnHour(double seconds, string expected) =>
        Assert.Equal(expected, TimerFormat.Countdown(TimeSpan.FromSeconds(seconds)));

    [Fact]
    public void Countdown_PartOfASecond_CountsAsAWholeOne()
    {
        Assert.Equal("0:01", TimerFormat.Countdown(TimeSpan.FromMilliseconds(100)));
        Assert.Equal("7:42", TimerFormat.Countdown(TimeSpan.FromSeconds(461.2)));
    }

    [Theory]
    [InlineData(0, AgoUnit.JustNow, 0)]
    [InlineData(59, AgoUnit.JustNow, 0)]
    [InlineData(60, AgoUnit.Minutes, 1)]
    [InlineData(300, AgoUnit.Minutes, 5)]
    [InlineData(3599, AgoUnit.Minutes, 59)]
    [InlineData(3600, AgoUnit.Hours, 1)]
    [InlineData(7500, AgoUnit.Hours, 2)]
    [InlineData(-10, AgoUnit.JustNow, 0)]
    public void Ago_PicksTheUnit(double seconds, AgoUnit unit, int amount) =>
        Assert.Equal((unit, amount), TimerFormat.Ago(TimeSpan.FromSeconds(seconds)));
}

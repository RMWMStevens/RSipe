using Microsoft.Extensions.Localization;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Client.Resources;
using RSipe.Lib.Timers;

namespace RSipe.App.Tests;

/// <summary>The texts of a step timer in the timers bar, the "All steps" rows and the timer control.</summary>
public sealed class RecipeTextTimerTests
{
    private static readonly IStringLocalizer<Strings> English = new EnglishWords();

    private static readonly DateTimeOffset Now = new(2026, 12, 1, 12, 0, 0, TimeSpan.Zero);

    private static readonly TimerKey Key = new(1, 0, 0);

    [Fact]
    public void TimerRowState_Running_ShowsTheTimeLeft()
    {
        var timer = StepTimer.Start(Key, "Pasta", TimeSpan.FromMinutes(10), Now);

        Assert.Equal("7:42", RecipeText.TimerRowState(English, timer, Now.AddSeconds(138)));
    }

    [Fact]
    public void TimerRowState_Paused_ShowsTheTimeLeftAndPaused()
    {
        var timer = StepTimer.Start(Key, "Pasta", TimeSpan.FromMinutes(10), Now).Pause(Now.AddMinutes(5));

        Assert.Equal("5:00 · Paused", RecipeText.TimerRowState(English, timer, Now.AddMinutes(6)));
    }

    [Theory]
    [InlineData(0, "Done")]
    [InlineData(30, "Done")]
    [InlineData(5 * 60, "Done, 5 min ago")]
    [InlineData(2 * 3600, "Done, 2 h ago")]
    public void TimerRowState_Done_SaysHowLongAgoOnceAMinutePassed(int secondsAgo, string expected)
    {
        var timer = StepTimer.Start(Key, "Pasta", TimeSpan.FromMinutes(10), Now).Settle(Now.AddMinutes(10));

        Assert.Equal(expected, RecipeText.TimerRowState(English, timer, Now.AddMinutes(10).AddSeconds(secondsAgo)));
    }

    [Theory]
    [InlineData(10, "Done")]
    [InlineData(90, "Done, 1 min ago")]
    [InlineData(3 * 3600, "Done, 3 h ago")]
    public void TimerDone_EndedAgo_SaysDoneWithTheUnitThatFits(int secondsAgo, string expected) =>
        Assert.Equal(expected, RecipeText.TimerDone(English, TimeSpan.FromSeconds(secondsAgo)));
}

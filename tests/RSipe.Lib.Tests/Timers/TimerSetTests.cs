using RSipe.Lib.Timers;

namespace RSipe.Lib.Tests.Timers;

/// <summary>The timer rules, with a clock the test moves by hand (every method takes the time).</summary>
public sealed class TimerSetTests
{
    private static readonly DateTimeOffset Noon = new(2026, 12, 8, 12, 0, 0, TimeSpan.Zero);
    private static readonly TimerKey Rice = new(7, 3, 0);
    private static readonly TimerKey Skewers = new(7, 4, 0);

    [Fact]
    public void Rename_MovesTheRecipesTimersToTheNewId()
    {
        var timers = new TimerSet();
        timers.Start(Rice, "Chicken satay", 12, Noon);
        timers.Start(new TimerKey(8, 0, 0), "Soup", 5, Noon);

        var moved = timers.Rename(7, 41);

        Assert.Equal([Rice], moved);
        Assert.Null(timers.Find(Rice));
        Assert.NotNull(timers.Find(Rice with { RecipeId = 41 }));
        Assert.Equal(2, timers.Timers.Count);
    }

    [Fact]
    public void Start_CountsDownFromTheDuration()
    {
        var timers = new TimerSet();

        Assert.True(timers.Start(Rice, "Chicken satay", 12, Noon));

        var timer = Assert.Single(timers.Timers);
        Assert.Equal(TimerState.Running, timer.State);
        Assert.Equal(TimeSpan.FromMinutes(12), timer.LeftAt(Noon));
        Assert.Equal(TimeSpan.FromMinutes(11) + TimeSpan.FromSeconds(30), timer.LeftAt(Noon.AddSeconds(30)));
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    [InlineData(1441)]
    public void Start_DurationOutsideOneToAnyDay_StartsNothing(int minutes)
    {
        var timers = new TimerSet();

        Assert.False(timers.Start(Rice, "Chicken satay", minutes, Noon));
        Assert.Empty(timers.Timers);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(1440)]
    public void Start_DurationAtTheLimits_Starts(int minutes) =>
        Assert.True(new TimerSet().Start(Rice, "Chicken satay", minutes, Noon));

    [Fact]
    public void Start_SecondTimerForTheSameStep_IsRefused()
    {
        var timers = new TimerSet();
        timers.Start(Rice, "Chicken satay", 12, Noon);

        Assert.False(timers.Start(Rice, "Chicken satay", 5, Noon.AddMinutes(1)));

        Assert.Equal(Noon.AddMinutes(12), Assert.Single(timers.Timers).EndsAt);
    }

    [Fact]
    public void Start_SameStepNumberInAnotherRecipe_RunsAlongside()
    {
        var timers = new TimerSet();

        timers.Start(new TimerKey(1, 2, 0), "Soup", 10, Noon);
        timers.Start(new TimerKey(2, 2, 0), "Bread", 40, Noon);

        Assert.Equal(["Soup", "Bread"], timers.Timers.Select(timer => timer.RecipeName));
    }

    [Fact]
    public void LeftAt_FromTheEndTimeAndTheClock_NotFromCountedTicks()
    {
        // The app was hidden for 7 minutes and ran no tick: the time left is still right.
        var timers = new TimerSet();
        timers.Start(Rice, "Chicken satay", 12, Noon);

        Assert.Equal(TimeSpan.FromMinutes(5), timers.Find(Rice)!.LeftAt(Noon.AddMinutes(7)));
        Assert.Equal(TimeSpan.Zero, timers.Find(Rice)!.LeftAt(Noon.AddMinutes(30)));
    }

    [Fact]
    public void PauseAndResume_KeepTheTimeLeft()
    {
        var timers = new TimerSet();
        timers.Start(Rice, "Chicken satay", 12, Noon);

        Assert.True(timers.Pause(Rice, Noon.AddMinutes(2)));
        var paused = timers.Find(Rice)!;
        Assert.Equal(TimerState.Paused, paused.State);
        Assert.Equal(TimeSpan.FromMinutes(10), paused.LeftAt(Noon.AddMinutes(2)));
        // The clock moves on while paused: the time left does not.
        Assert.Equal(TimeSpan.FromMinutes(10), paused.LeftAt(Noon.AddHours(3)));

        Assert.True(timers.Resume(Rice, Noon.AddHours(3)));
        var resumed = timers.Find(Rice)!;
        Assert.Equal(TimerState.Running, resumed.State);
        Assert.Equal(Noon.AddHours(3).AddMinutes(10), resumed.EndsAt);
    }

    [Fact]
    public void PauseAndResume_WrongState_ChangeNothing()
    {
        var timers = new TimerSet();
        timers.Start(Rice, "Chicken satay", 12, Noon);

        Assert.False(timers.Resume(Rice, Noon), "a running timer cannot resume");
        timers.Pause(Rice, Noon.AddMinutes(1));
        Assert.False(timers.Pause(Rice, Noon.AddMinutes(2)), "a paused timer cannot pause again");
        Assert.False(timers.Pause(Skewers, Noon), "no timer on that step");
        Assert.False(timers.Resume(Skewers, Noon), "no timer on that step");
    }

    [Fact]
    public void Stop_RemovesTheTimerInAnyState()
    {
        var timers = new TimerSet();
        timers.Start(Rice, "Chicken satay", 12, Noon);
        timers.Start(Skewers, "Chicken satay", 10, Noon);
        timers.Pause(Skewers, Noon.AddMinutes(1));

        Assert.True(timers.Stop(Rice));
        Assert.True(timers.Stop(Skewers));
        Assert.False(timers.Stop(Rice));
        Assert.Empty(timers.Timers);
    }

    [Fact]
    public void Settle_AtTheEnd_ReturnsTheTimerOnceAndKeepsItDone()
    {
        var timers = new TimerSet();
        timers.Start(Rice, "Chicken satay", 12, Noon);
        timers.Start(Skewers, "Chicken satay", 20, Noon);

        Assert.Empty(timers.Settle(Noon.AddMinutes(11)));

        var alerts = timers.Settle(Noon.AddMinutes(12));
        Assert.Equal([Rice], alerts.Select(timer => timer.Key));
        Assert.Empty(timers.Settle(Noon.AddMinutes(13)));

        var done = timers.Find(Rice)!;
        Assert.Equal(TimerState.Done, done.State);
        Assert.True(done.Alerted);
        Assert.Equal(TimeSpan.FromMinutes(1), done.EndedAgo(Noon.AddMinutes(13)));
        Assert.Equal(TimerState.Running, timers.Find(Skewers)!.State);
    }

    [Fact]
    public void Settle_TimersThatEndTogether_ComeBackTogether()
    {
        var timers = new TimerSet();
        timers.Start(Rice, "Chicken satay", 12, Noon);
        timers.Start(Skewers, "Chicken satay", 12, Noon.AddSeconds(5));

        var alerts = timers.Settle(Noon.AddMinutes(20));

        Assert.Equal([Rice, Skewers], alerts.Select(timer => timer.Key));
    }

    [Fact]
    public void Settle_PausedTimer_NeverEnds()
    {
        var timers = new TimerSet();
        timers.Start(Rice, "Chicken satay", 12, Noon);
        timers.Pause(Rice, Noon.AddMinutes(1));

        Assert.Empty(timers.Settle(Noon.AddDays(2)));
        Assert.Equal(TimerState.Paused, timers.Find(Rice)!.State);
    }

    [Fact]
    public void Settle_TimerThatEndedWhileTheAppWasClosed_AlertsOnceAfterARestart()
    {
        var timers = new TimerSet();
        timers.Start(Rice, "Chicken satay", 12, Noon);
        timers.Start(Skewers, "Chicken satay", 10, Noon);
        timers.Settle(Noon.AddMinutes(10));
        var stored = TimerText.Encode(timers.Timers);

        // The app closes at 12:10 and opens again at 12:25.
        var restarted = new TimerSet(TimerText.Decode(stored));
        var alerts = restarted.Settle(Noon.AddMinutes(25));

        Assert.Equal([Rice], alerts.Select(timer => timer.Key));
        Assert.Equal(TimeSpan.FromMinutes(13), restarted.Find(Rice)!.EndedAgo(Noon.AddMinutes(25)));
        Assert.Empty(restarted.Settle(Noon.AddMinutes(26)));
    }

    [Fact]
    public void NeedsScreenOn_OnlyForARunningTimerThatEndsWithinTheHour()
    {
        var timers = new TimerSet();
        Assert.False(timers.NeedsScreenOn(Noon));

        timers.Start(Rice, "Pulled pork", 120, Noon);
        Assert.False(timers.NeedsScreenOn(Noon), "a 2 hour timer alone does not hold the screen");
        Assert.False(timers.NeedsScreenOn(Noon.AddMinutes(59)));
        Assert.True(timers.NeedsScreenOn(Noon.AddMinutes(60)), "it does once an hour is left");

        timers.Pause(Rice, Noon.AddMinutes(90));
        Assert.False(timers.NeedsScreenOn(Noon.AddMinutes(90)), "a paused timer holds nothing");

        timers.Resume(Rice, Noon.AddMinutes(90));
        timers.Start(Skewers, "Pulled pork", 10, Noon.AddMinutes(90));
        Assert.True(timers.NeedsScreenOn(Noon.AddMinutes(90)));
    }

    [Fact]
    public void NeedsScreenOn_FinishedTimer_HoldsNothing()
    {
        var timers = new TimerSet();
        timers.Start(Rice, "Chicken satay", 12, Noon);
        timers.Settle(Noon.AddMinutes(12));

        Assert.False(timers.NeedsScreenOn(Noon.AddMinutes(12)));
        Assert.False(timers.AnyRunning);
    }
}

using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>The schedule that who is signed in and the recipe lists and searches share (docs/features/accounts.md).</summary>
public sealed class RetryLoopTests
{
    private readonly List<TimeSpan> _waits = [];

    [Fact]
    public void Wait_IsTwoFiveFifteenThirtyThenEverySixtySeconds()
    {
        Assert.Equal([2, 5, 15, 30, 60, 60, 60], Enumerable.Range(1, 7).Select(failures => (int)RetryLoop.Wait(failures).TotalSeconds));
    }

    [Fact]
    public async Task RunAsync_AnAttemptSettles_StopsWithoutAnotherWait()
    {
        var calls = 0;

        await RetryLoop.RunAsync(TimeSpan.Zero, () => Task.FromResult<TimeSpan?>(++calls < 3 ? TimeSpan.Zero : null), () => false, CancellationToken.None, Delay);

        Assert.Equal(3, calls);
        Assert.Equal([2, 5, 15], _waits.Select(wait => (int)wait.TotalSeconds));
    }

    [Fact]
    public async Task RunAsync_AMinimumLongerThanTheStep_WaitsTheMinimum()
    {
        var calls = 0;

        await RetryLoop.RunAsync(TimeSpan.FromSeconds(20), () => Task.FromResult<TimeSpan?>(++calls < 2 ? TimeSpan.FromSeconds(1) : null), () => false, CancellationToken.None, Delay);

        Assert.Equal([20, 5], _waits.Select(wait => (int)wait.TotalSeconds));
    }

    [Fact]
    public async Task RunAsync_Paused_EndsWithoutAnotherAttempt()
    {
        var calls = 0;

        await RetryLoop.RunAsync(TimeSpan.Zero, () => { calls++; return Task.FromResult<TimeSpan?>(TimeSpan.Zero); }, () => true, CancellationToken.None, Delay);

        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task RunAsync_Cancelled_EndsWithoutAnotherAttempt()
    {
        using var cancellation = new CancellationTokenSource();
        var calls = 0;

        await RetryLoop.RunAsync(TimeSpan.Zero, () => { calls++; return Task.FromResult<TimeSpan?>(TimeSpan.Zero); }, () => false, cancellation.Token, async (wait, token) =>
        {
            await Delay(wait, token);
            if (calls == 2)
            {
                await cancellation.CancelAsync();
            }

            token.ThrowIfCancellationRequested();
        });

        Assert.Equal(2, calls);
    }

    [Fact]
    public async Task WhileFailedAsync_TheFlagIsClearAlready_MakesNoCall()
    {
        var calls = 0;

        await RetryLoop.WhileFailedAsync(() => false, () => { calls++; return Task.CompletedTask; }, () => false, CancellationToken.None, Delay);

        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task WhileFailedAsync_TheLoadFailsTwiceThenWorks_AsksThreeTimesOnTheSchedule()
    {
        var calls = 0;
        var failed = true;

        await RetryLoop.WhileFailedAsync(() => failed, () => { failed = ++calls < 3; return Task.CompletedTask; }, () => false, CancellationToken.None, Delay);

        Assert.Equal(3, calls);
        Assert.Equal([2, 5, 15], _waits.Select(wait => (int)wait.TotalSeconds));
    }

    [Fact]
    public async Task WhileFailedAsync_AnotherPathClearsTheFlagWhileWaiting_EndsWithoutACall()
    {
        var calls = 0;
        var failed = true;

        await RetryLoop.WhileFailedAsync(() => failed, () => { calls++; return Task.CompletedTask; }, () => false, CancellationToken.None, (wait, token) =>
        {
            failed = false;
            return Delay(wait, token);
        });

        Assert.Equal(0, calls);
    }

    [Fact]
    public async Task WhileFailedAsync_TheApiIsUnreachable_EndsWithoutACall()
    {
        var calls = 0;

        await RetryLoop.WhileFailedAsync(() => true, () => { calls++; return Task.CompletedTask; }, () => true, CancellationToken.None, Delay);

        Assert.Equal(0, calls);
    }

    private Task Delay(TimeSpan wait, CancellationToken cancellation)
    {
        _waits.Add(wait);
        return Task.CompletedTask;
    }
}

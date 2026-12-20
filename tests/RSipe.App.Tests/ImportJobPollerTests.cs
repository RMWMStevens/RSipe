using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>The loop that asks for the photo import jobs while one reads (docs/features/photo-import.md).</summary>
public sealed class ImportJobPollerTests
{
    private readonly List<TimeSpan> _waits = [];

    private Task Delay(TimeSpan wait, CancellationToken cancellation)
    {
        _waits.Add(wait);
        return Task.CompletedTask;
    }

    [Fact]
    public async Task RunAsync_AsksEveryThreeSeconds_UntilNoJobReads()
    {
        var calls = 0;

        await ImportJobPoller.RunAsync(() => Task.FromResult(++calls < 3), () => true, CancellationToken.None, Delay);

        Assert.Equal(3, calls);
        Assert.Equal([3, 3, 3], _waits.Select(wait => (int)wait.TotalSeconds));
    }

    [Fact]
    public async Task RunAsync_HiddenPage_AsksNothing_ButKeepsWaiting()
    {
        var calls = 0;
        var visible = false;
        var waits = 0;

        async Task Wait(TimeSpan wait, CancellationToken cancellation)
        {
            await Delay(wait, cancellation);
            if (++waits == 3)
            {
                visible = true;
            }
        }

        await ImportJobPoller.RunAsync(() => { calls++; return Task.FromResult(false); }, () => visible, CancellationToken.None, Wait);

        Assert.Equal(1, calls);
        Assert.Equal(3, waits);
    }

    [Fact]
    public async Task RunAsync_ThePageCloses_EndsWithoutAnotherCall()
    {
        using var closed = new CancellationTokenSource();
        var calls = 0;

        async Task Wait(TimeSpan wait, CancellationToken cancellation)
        {
            await closed.CancelAsync();
            cancellation.ThrowIfCancellationRequested();
        }

        await ImportJobPoller.RunAsync(() => { calls++; return Task.FromResult(true); }, () => true, closed.Token, Wait);

        Assert.Equal(0, calls);
    }
}

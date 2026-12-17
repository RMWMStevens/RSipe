namespace RSipe.App.Hosting;

/// <summary>
/// A background service that sweeps once a day: the first time a few minutes after the start (so the start does no database
/// or disk work), then every day. <see cref="SweepOnceAsync"/> logs its own failure, so the next day's sweep still runs.
/// </summary>
public abstract class DailySweepService : BackgroundService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    /// <summary>Sweeps once. A failure is logged, not thrown.</summary>
    public abstract Task SweepOnceAsync(CancellationToken cancellationToken);

    protected sealed override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstDelay, stoppingToken);
            using var timer = new PeriodicTimer(Interval);
            do
            {
                await SweepOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
        }
    }
}

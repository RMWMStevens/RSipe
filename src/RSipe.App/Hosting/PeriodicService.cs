namespace RSipe.App.Hosting;

/// <summary>
/// A background service that runs <see cref="RunOnceAsync"/> over and over: the first time after a delay (so the start does
/// no database or disk work), then at a fixed interval. <see cref="RunOnceAsync"/> logs its own failure, so the next run still happens.
/// </summary>
/// <param name="firstDelay">The wait between the start and the first run.</param>
/// <param name="interval">The time between two runs.</param>
public abstract class PeriodicService(TimeSpan firstDelay, TimeSpan interval) : BackgroundService
{
    /// <summary>Runs once. A failure is logged, not thrown.</summary>
    protected abstract Task RunOnceAsync(CancellationToken cancellationToken);

    protected sealed override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(firstDelay, stoppingToken);
            using var timer = new PeriodicTimer(interval);
            do
            {
                await RunOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
        }
    }
}

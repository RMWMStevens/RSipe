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

    /// <summary>Returns the day <paramref name="months"/> months before today (UTC), the cutoff of a 12-month sweep.</summary>
    public static DateOnly MonthsBack(TimeProvider clock, int months) => DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddMonths(-months);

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

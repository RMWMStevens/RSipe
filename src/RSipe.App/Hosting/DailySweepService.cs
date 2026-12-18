namespace RSipe.App.Hosting;

/// <summary>
/// A background service that sweeps once a day: the first time a few minutes after the start (so the start does no database
/// or disk work), then every day. <see cref="SweepOnceAsync"/> logs its own failure, so the next day's sweep still runs.
/// </summary>
public abstract class DailySweepService() : PeriodicService(TimeSpan.FromMinutes(5), TimeSpan.FromDays(1))
{
    /// <summary>Sweeps once. A failure is logged, not thrown.</summary>
    public abstract Task SweepOnceAsync(CancellationToken cancellationToken);

    protected sealed override Task RunOnceAsync(CancellationToken cancellationToken) => SweepOnceAsync(cancellationToken);
}

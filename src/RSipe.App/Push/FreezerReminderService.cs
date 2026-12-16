namespace RSipe.App.Push;

/// <summary>
/// Every 5 minutes, sends the freezer reminders that are due (<see cref="FreezerReminderOrchestrator"/>). The first run
/// is a minute after the start, so the start does no database work. A failed run is logged; the next one still runs.
/// </summary>
public sealed class FreezerReminderService(IServiceScopeFactory scopes, ILogger<FreezerReminderService> logger) : BackgroundService
{
    private const string ZoneId = "Europe/Amsterdam";

    private static readonly TimeSpan FirstDelay = TimeSpan.FromMinutes(1);
    private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

    /// <summary>
    /// Reminder times and days are Amsterdam's. Found when the app starts, so a server without time-zone data fails
    /// its health check and the deploy switches back.
    /// </summary>
    public TimeZoneInfo Zone { get; } = TimeZoneInfo.FindSystemTimeZoneById(ZoneId);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstDelay, stoppingToken);
            using var timer = new PeriodicTimer(Interval);
            do
            {
                await SendOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
        }
    }

    /// <summary>Sends the due reminders once. A failure is logged, not thrown.</summary>
    public async Task SendOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<FreezerReminderOrchestrator>().SendDueAsync(Zone, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Freezer reminders failed");
        }
    }
}

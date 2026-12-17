using RSipe.App.Hosting;

namespace RSipe.App.Push;

/// <summary>
/// Every 5 minutes, sends the freezer reminders that are due (<see cref="FreezerReminderOrchestrator"/>). The first run
/// is a minute after the start, so the start does no database work. A failed run is logged; the next one still runs.
/// </summary>
public sealed class FreezerReminderService(IServiceScopeFactory scopes, ILogger<FreezerReminderService> logger)
    : PeriodicService(TimeSpan.FromMinutes(1), TimeSpan.FromMinutes(5))
{
    private const string ZoneId = "Europe/Amsterdam";

    // Reminder times and days are Amsterdam's. Found when the app starts, so a server without time-zone data fails its
    // health check and the deploy switches back.
    private readonly TimeZoneInfo _zone = TimeZoneInfo.FindSystemTimeZoneById(ZoneId);

    protected override Task RunOnceAsync(CancellationToken cancellationToken) => SendOnceAsync(cancellationToken);

    /// <summary>Sends the due reminders once. A failure is logged, not thrown.</summary>
    public async Task SendOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<FreezerReminderOrchestrator>().SendDueAsync(_zone, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Freezer reminders failed");
        }
    }
}

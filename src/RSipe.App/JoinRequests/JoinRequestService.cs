using RSipe.App.Hosting;

namespace RSipe.App.JoinRequests;

/// <summary>
/// Every 15 minutes, the first time a few minutes after the start: deletes requests to join without an answer and sends
/// the list mail when one is due (<see cref="JoinRequestNoticeOrchestrator.SweepAsync"/>). A failed run is logged; the
/// next one still runs.
/// </summary>
public sealed class JoinRequestService(IServiceScopeFactory scopes, ILogger<JoinRequestService> logger)
    : PeriodicService(TimeSpan.FromMinutes(5), TimeSpan.FromMinutes(15))
{
    /// <summary>Runs once. A failure is logged, not thrown.</summary>
    public async Task SweepOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<JoinRequestNoticeOrchestrator>().SweepAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Join request sweep failed");
        }
    }

    protected override Task RunOnceAsync(CancellationToken cancellationToken) => SweepOnceAsync(cancellationToken);
}

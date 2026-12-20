using RSipe.App.Hosting;

namespace RSipe.App.Import;

/// <summary>
/// Sweeps the photo import jobs once a day: it ends a job that was stopped by a restart, and deletes the done and failed jobs
/// 30 days after they finished (<see cref="ImportJobOrchestrator.KeepFor"/>), with the read they hold. A failed run is
/// logged; the next day's run still runs. See docs/features/photo-import.md.
/// </summary>
public sealed class ImportJobSweepService(IServiceScopeFactory scopes, ILogger<ImportJobSweepService> logger) : DailySweepService
{
    /// <summary>Sweeps once. A failure is logged, not thrown.</summary>
    public override async Task SweepOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            var deleted = await scope.ServiceProvider.GetRequiredService<ImportJobOrchestrator>().SweepAsync(cancellationToken);
            if (deleted > 0)
            {
                logger.LogInformation("Import job sweep deleted {Jobs} old jobs", deleted);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Import job sweep failed");
        }
    }
}

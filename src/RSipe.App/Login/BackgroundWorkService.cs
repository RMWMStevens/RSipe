namespace RSipe.App.Login;

/// <summary>Runs the work of <see cref="BackgroundWork"/>. A failure is logged and the next piece runs.</summary>
public sealed class BackgroundWorkService(BackgroundWork work, IServiceScopeFactory scopes, ILogger<BackgroundWorkService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var piece in work.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await piece(scope.ServiceProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Background work failed");
            }
        }
    }
}

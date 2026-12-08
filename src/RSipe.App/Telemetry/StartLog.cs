using RSipe.App.Health;

namespace RSipe.App.Telemetry;

/// <summary>
/// Logs one line once the app has started and listens, with the version that
/// <c>GET /api/v1/health</c> returns.
/// </summary>
public sealed class StartLog(ILogger<StartLog> logger, IHostApplicationLifetime lifetime) : IHostedService
{
    // A hosted service starts before the server listens; ApplicationStarted comes after it.
    public Task StartAsync(CancellationToken cancellationToken)
    {
        lifetime.ApplicationStarted.Register(() => logger.LogInformation("RSipe {Version} started", HealthEndpoints.Version));
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

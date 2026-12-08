using RSipe.Lib.Versioning;

namespace RSipe.App.Telemetry;

/// <summary>
/// Logs one line when the app starts, with the version that <c>GET /api/v1/health</c> returns too.
/// </summary>
public sealed class StartLog(ILogger<StartLog> logger) : IHostedService
{
    /// <summary>The app's build version, for example <c>0.1.0+abc1234</c>.</summary>
    public static readonly string Version = AppVersion.Of(typeof(StartLog).Assembly);

    public Task StartAsync(CancellationToken cancellationToken)
    {
        logger.LogInformation("RSipe {Version} started", Version);
        return Task.CompletedTask;
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

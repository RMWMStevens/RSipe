using System.Data.Common;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.Lib;
using RSipe.Lib.Health;
using RSipe.Lib.Versioning;

namespace RSipe.App.Health;

public static class HealthEndpoints
{
    private const string LogCategory = "RSipe.App.Health";

    /// <summary>The app's build version, for example <c>0.1.0+abc1234</c>.</summary>
    public static readonly string Version = AppVersion.Of(typeof(HealthEndpoints).Assembly);

    /// <summary>
    /// Maps <c>GET /api/v1/health</c>: 200 when the database opens and no migration is pending,
    /// otherwise 503. Anonymous on purpose: the deploy script, the CI deploy job, the app and the uptime check call it without a login.
    /// </summary>
    public static IEndpointRouteBuilder MapHealthEndpoint(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(HealthResponse.Path, GetHealthAsync);
        return endpoints;
    }

    private static async Task<IResult> GetHealthAsync(
        RSipeDbContext database,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger(LogCategory);

        // Without this check a missing file or folder counts as "every migration pending":
        // EF Core treats a database that does not exist as one without a migration history.
        if (!await database.Database.CanConnectAsync(cancellationToken))
        {
            logger.LogWarning("Health check failed: the database file was not found");
            return Respond(HealthStatus.Unavailable);
        }

        try
        {
            var pendingMigrations = (await database.Database.GetPendingMigrationsAsync(cancellationToken)).Count();
            if (pendingMigrations == 0)
                return Respond(HealthStatus.Ok);

            logger.LogWarning("Health check failed: {PendingMigrations} migrations are pending", pendingMigrations);
        }
        catch (DbException exception)
        {
            logger.LogWarning(exception, "Health check failed: the file is not a readable SQLite database");
        }

        return Respond(HealthStatus.Unavailable);
    }

    private static JsonHttpResult<HealthResponse> Respond(HealthStatus status) =>
        TypedResults.Json(
            new HealthResponse(status, Version),
            RSipeJsonContext.Default.HealthResponse,
            statusCode: status == HealthStatus.Ok ? StatusCodes.Status200OK : StatusCodes.Status503ServiceUnavailable);
}

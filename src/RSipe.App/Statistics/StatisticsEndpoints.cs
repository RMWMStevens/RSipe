using System.Globalization;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Statistics;

namespace RSipe.App.Statistics;

/// <summary>
/// <c>GET /api/v1/statistics?today=2026-12-24</c>, for signed-in members. <c>today</c> is the device's day, which
/// says which week and month run; it must lie within a day of the server's UTC day, or the answer is 400.
/// </summary>
public static class StatisticsEndpoints
{
    public static IEndpointRouteBuilder MapStatisticsEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup(StatisticsPaths.Base)
            .AddEndpointFilter<RequireMemberFilter>()
            .AddEndpointFilter<JsonOnlyFilter>();
        group.MapGet("", ReadAsync);
        return endpoints;
    }

    private static async Task<IResult> ReadAsync(
        HttpContext context,
        StatisticsOrchestrator statistics,
        TimeProvider clock,
        ILoggerFactory loggers,
        CancellationToken cancellationToken,
        string? today = null)
    {
        var serverDay = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        if (!DateOnly.TryParseExact(today, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
            || Math.Abs(day.DayNumber - serverDay.DayNumber) > 1)
        {
            loggers.CreateLogger("RSipe.App.Statistics").LogWarning("Statistics: call rejected, the day is not valid");
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The day is not valid.");
        }

        return TypedResults.Json(await statistics.ReadAsync(Members.Id(context.User), day, cancellationToken),
            RSipeJsonContext.Default.CookingStatistics);
    }
}

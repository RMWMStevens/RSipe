using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Statistics;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the statistics API. The call answers with an <see cref="ApiResult{T}"/> instead of throwing.
/// Scoped like the HttpClient it uses.
/// </summary>
public sealed class StatisticsApi(HttpClient http, ILogger<StatisticsApi> logger, ApiStatus status)
{
    /// <summary>The numbers up to <paramref name="today"/>, the device's day.</summary>
    public Task<ApiResult<CookingStatistics>> ReadAsync(DateOnly today) =>
        ApiCall.SendAsync(() => http.GetAsync(StatisticsPaths.Of(today)), RSipeJsonContext.Default.CookingStatistics,
            _ => Task.FromResult(new ApiResult<CookingStatistics>(ApiOutcome.Invalid, default, [])), logger, status);
}

using System.Text.Json;
using System.Threading.RateLimiting;

namespace RSipe.App.ClientErrors;

public static class ClientErrorEndpoints
{
    public const string Path = "/api/v1/client-errors";

    /// <summary>The log category of the reports, so they can be told apart from server errors.</summary>
    public const string LogCategory = "RSipe.ClientErrors";

    public const int MaxBodyBytes = 16 * 1024;
    public const int ReportsPerMinute = 20;
    public const int MaxMessageLength = 1_000;
    public const int MaxStackLength = 8_000;
    public const int MaxVersionLength = 100;
    public const int MaxPathLength = 300;

    /// <summary>
    /// Maps <c>POST /api/v1/client-errors</c>: logs one error report from the app as an
    /// <c>Error</c> and answers 204. Anonymous on purpose: errors before sign-in count too.
    /// </summary>
    /// <remarks>
    /// The checks, in order: 403 for a request from another site, 415 when the body is not JSON, 413
    /// above <see cref="MaxBodyBytes"/>, 400 for a report that is not valid, and 429 above
    /// <see cref="ReportsPerMinute"/> reports a minute for all senders together. Only valid reports
    /// count toward the limit, so junk can't use it up.
    /// </remarks>
    public static IEndpointRouteBuilder MapClientErrorEndpoint(this IEndpointRouteBuilder endpoints)
    {
        var limiter = new FixedWindowRateLimiter(new FixedWindowRateLimiterOptions
        {
            PermitLimit = ReportsPerMinute,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0,
            AutoReplenishment = true,
        });
        var services = endpoints.ServiceProvider;
        services.GetRequiredService<IHostApplicationLifetime>().ApplicationStopped.Register(limiter.Dispose);
        var logger = services.GetRequiredService<ILoggerFactory>().CreateLogger(LogCategory);

        endpoints.MapPost(Path, (HttpRequest request) => PostAsync(request, limiter, logger));
        return endpoints;
    }

    private static async Task<IResult> PostAsync(HttpRequest request, RateLimiter limiter, ILogger logger)
    {
        // Browsers send Sec-Fetch-Site; a request without it, from an old browser or a script, is
        // let through. A form on another site can't send JSON without a CORS check, which fails.
        if (request.Headers.TryGetValue("Sec-Fetch-Site", out var site) && site != "same-origin")
            return TypedResults.StatusCode(StatusCodes.Status403Forbidden);

        if (!request.HasJsonContentType())
            return TypedResults.StatusCode(StatusCodes.Status415UnsupportedMediaType);

        if (request.ContentLength > MaxBodyBytes)
            return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);

        // A body without Content-Length is read up to one byte past the limit.
        var body = await ReadAtMostAsync(request.Body, MaxBodyBytes + 1, request.HttpContext.RequestAborted);
        if (body.Length > MaxBodyBytes)
            return TypedResults.StatusCode(StatusCodes.Status413PayloadTooLarge);

        ClientErrorReport? report;
        try
        {
            report = JsonSerializer.Deserialize(body.Span, ClientErrorJsonContext.Default.ClientErrorReport);
        }
        catch (JsonException)
        {
            return TypedResults.StatusCode(StatusCodes.Status400BadRequest);
        }

        if (report is null || !report.IsValid)
            return TypedResults.StatusCode(StatusCodes.Status400BadRequest);

        using var lease = limiter.AttemptAcquire();
        if (!lease.IsAcquired)
            return TypedResults.StatusCode(StatusCodes.Status429TooManyRequests);

        logger.LogError(
            "Client error ({Kind}) on {Page}, app {Version}: {Message} {Stack}",
            report.Kind,
            Cut(report.Path, MaxPathLength),
            Cut(report.Version, MaxVersionLength),
            Cut(report.Message, MaxMessageLength),
            Cut(report.Stack, MaxStackLength));

        return TypedResults.NoContent();
    }

    private static async Task<ReadOnlyMemory<byte>> ReadAtMostAsync(Stream stream, int maxBytes, CancellationToken cancellationToken)
    {
        var buffer = new byte[maxBytes];
        var length = 0;
        int read;
        while (length < maxBytes && (read = await stream.ReadAsync(buffer.AsMemory(length), cancellationToken)) > 0)
        {
            length += read;
        }

        return buffer.AsMemory(0, length);
    }

    // Cuts before a surrogate pair rather than through it.
    private static string? Cut(string? value, int maxLength)
    {
        if (value is null || value.Length <= maxLength)
            return value;

        var length = char.IsHighSurrogate(value[maxLength - 1]) ? maxLength - 1 : maxLength;
        return value[..length];
    }
}

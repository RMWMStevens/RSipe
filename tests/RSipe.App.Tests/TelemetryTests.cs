using System.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Trace;
using RSipe.App.Telemetry;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.Lib.Accounts;
using RSipe.Lib.Health;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;
using RSipe.Lib.Versioning;
using static RSipe.App.Tests.Support.TelemetryCapture;

namespace RSipe.App.Tests;

public sealed class TelemetryTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Startup_WithoutEndpoint_RegistersNoExport()
    {
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);

        var response = await factory.CreateClient().GetAsync(new Uri(HealthResponse.Path, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null(factory.Services.GetService<TracerProvider>());
        Assert.Null(factory.Services.GetService<MeterProvider>());
        Assert.DoesNotContain(
            factory.Services.GetServices<ILoggerProvider>(),
            provider => provider.GetType().Namespace?.StartsWith("OpenTelemetry", StringComparison.Ordinal) == true);
    }

    [Theory]
    [InlineData("not a url")]
    [InlineData("localhost:5090/api/default")]
    [InlineData("ftp://127.0.0.1:5090/api/default")]
    public async Task Startup_EndpointNotAnHttpUrl_StopsWithMessageThatNamesSetting(string endpoint)
    {
        await using var factory = new AppFactory();
        using var app = factory.WithWebHostBuilder(builder => builder.UseSetting(TelemetryExtensions.EndpointSetting, endpoint));

        var exception = Assert.ThrowsAny<Exception>(app.CreateClient);

        Assert.Contains(TelemetryExtensions.EndpointSetting, exception.GetBaseException().Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Request_GivesSpanWithMethodRouteStatusAndDuration()
    {
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);
        using var app = factory.WithWebHostBuilder(capture.Configure);
        var traceId = ActivityTraceId.CreateRandom();

        var response = await app.CreateClient().SendAsync(TracedGet(HealthResponse.Path, traceId), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var span = await capture.WaitForSpanAsync(span => IsServerSpan(span, traceId), Token);
        Assert.Equal("GET", span.GetTagItem("http.request.method"));
        Assert.Equal(HealthResponse.Path, span.GetTagItem("http.route"));
        Assert.Equal(200, span.GetTagItem("http.response.status_code"));
        Assert.Equal(ActivityStatusCode.Unset, span.Status);
        Assert.True(span.Duration > TimeSpan.Zero);
    }

    [Fact]
    public async Task Request_GivesRequestDurationMetricPerRouteAndStatus()
    {
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);
        using var app = factory.WithWebHostBuilder(capture.Configure);

        await app.CreateClient().GetAsync(new Uri(HealthResponse.Path, UriKind.Relative), Token);
        await app.CreateClient().GetAsync(new Uri("/api/does-not-exist", UriKind.Relative), Token);
        app.Services.GetRequiredService<MeterProvider>().ForceFlush();

        // .NET's meter listeners are shared, so other tests' apps can add series of their own.
        var points = capture.Metrics.Snapshot()
            .Where(metric => metric.Name == "http.server.request.duration")
            .SelectMany(metric => metric.MetricPoints)
            .Select(point => TagsOf(point.Tags))
            .ToList();
        Assert.Contains(points, tags => Equals(tags.GetValueOrDefault("http.route"), HealthResponse.Path)
            && Equals(tags.GetValueOrDefault("http.response.status_code"), 200));
        Assert.Contains(points, tags => Equals(tags.GetValueOrDefault("http.response.status_code"), 404));
    }

    [Fact]
    public async Task RuntimeMetrics_AreExported()
    {
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        using var app = factory.WithWebHostBuilder(capture.Configure);

        _ = app.Services;
        app.Services.GetRequiredService<MeterProvider>().ForceFlush();

        var names = capture.Metrics.Snapshot().Select(metric => metric.Name).ToHashSet();
        Assert.Contains("dotnet.process.memory.working_set", names);
        Assert.Contains("dotnet.process.cpu.time", names);
        Assert.Contains("dotnet.gc.collections", names);
        Assert.Contains("dotnet.thread_pool.thread.count", names);
    }

    // The health call reads the migration history; the second query sends a value as a parameter.
    [Fact]
    public async Task DatabaseCommands_GiveSpansWithSqlTextButNoParameterValues()
    {
        const string ParameterValue = "parameter-value-7f3a91";
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);
        using var app = factory.WithWebHostBuilder(capture.Configure);

        await app.CreateClient().GetAsync(new Uri(HealthResponse.Path, UriKind.Relative), Token);
        await using (var scope = app.Services.CreateAsyncScope())
        {
            var database = scope.ServiceProvider.GetRequiredService<RSipeDbContext>();
            var echoed = await database.Database.SqlQuery<string>($"SELECT {ParameterValue} AS \"Value\"").SingleAsync(Token);
            Assert.Equal(ParameterValue, echoed);
        }

        var historySpan = await capture.WaitForSpanAsync(
            span => QueryTextOf(span)?.Contains("__EFMigrationsHistory", StringComparison.Ordinal) == true, Token);
        Assert.Equal(ActivityKind.Client, historySpan.Kind);
        Assert.True(historySpan.Duration > TimeSpan.Zero);
        // Other tests run queries with AS "Value" too, and their spans reach this capture (see TelemetryCapture):
        // match the parameter as well.
        await capture.WaitForSpanAsync(
            span => QueryTextOf(span) is { } text
                && text.Contains("AS \"Value\"", StringComparison.Ordinal)
                && text.Contains("@p0", StringComparison.Ordinal), Token);
        Assert.DoesNotContain(capture.Spans.Snapshot().SelectMany(TagValuesOf), value => value.Contains(ParameterValue, StringComparison.Ordinal));
    }

    // The search words go into the SQL as parameters, so no span or log holds the search text (docs/features/logging.md).
    // The command log is turned on for this test: at the app's own level (Warning) only a failed command logs its
    // SQL, and that log is exactly what must not hold the search text either.
    [Fact]
    public async Task Search_KeepsTheSearchTextOutOfEverySpanAndLog()
    {
        const string Word = "qqzzxxword";
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);
        using var app = factory.WithWebHostBuilder(builder =>
        {
            capture.Configure(builder);
            builder.UseSetting("Logging:LogLevel:Microsoft.EntityFrameworkCore.Database.Command", "Information");
        });
        var cook = app.CreateClientFor(ShareKit.Cook);
        await ShareKit.CreatePublishedAsync(cook);
        var traceId = ActivityTraceId.CreateRandom();

        var response = await cook.SendAsync(TracedGet(RecipePaths.Recipes + "?q=" + Word, traceId), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        await capture.WaitForSpanAsync(span => IsServerSpan(span, traceId), Token);
        // Flushes the spans that ended with the answer, so the assertion sees the SQL of this search too.
        app.Services.GetRequiredService<TracerProvider>().ForceFlush();
        await capture.WaitForSpanAsync(span => span.TraceId == traceId && QueryTextOf(span) is not null, Token);
        // Waits for the command log of the search itself, so the assertion sees the SQL text the app logged.
        await capture.WaitForLogAsync(log => log.FormattedMessage?.Contains("instr", StringComparison.Ordinal) == true, Token);
        var exported = capture.Spans.Snapshot().Where(span => span.TraceId == traceId).SelectMany(TagValuesOf)
            .Concat(capture.Logs.Snapshot().SelectMany(log => log.Attributes ?? []).Select(attribute => $"{attribute.Value}"))
            .Concat(capture.Logs.Snapshot().Select(log => log.FormattedMessage ?? string.Empty))
            .ToList();
        Assert.DoesNotContain(exported, value => value.Contains(Word, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Request_UnhandledException_LogsErrorWithTraceIdAndMarksSpanFailed()
    {
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        using var app = factory.WithWebHostBuilder(builder =>
        {
            capture.Configure(builder);
            // Synthetic failure: resolving the health endpoint's database throws.
            builder.ConfigureTestServices(services =>
                services.AddScoped<RSipeDbContext>(_ => throw new InvalidOperationException("Synthetic test failure")));
        });
        var traceId = ActivityTraceId.CreateRandom();

        var response = await app.CreateClient().SendAsync(TracedGet(HealthResponse.Path, traceId), Token);

        Assert.Equal(HttpStatusCode.InternalServerError, response.StatusCode);
        var span = await capture.WaitForSpanAsync(span => IsServerSpan(span, traceId), Token);
        // The exception handler answers 500, so the span names the status; the log names the exception.
        Assert.Equal(ActivityStatusCode.Error, span.Status);
        Assert.Equal("500", span.GetTagItem("error.type"));
        var log = await capture.WaitForLogAsync(log => log.Exception is InvalidOperationException, Token);
        Assert.Equal(LogLevel.Error, log.LogLevel);
        Assert.Equal(span.TraceId, log.TraceId);
        Assert.NotNull(log.Exception?.StackTrace);
    }

    [Fact]
    public async Task Startup_LogsVersionThatHealthReturns()
    {
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        using var app = factory.WithWebHostBuilder(capture.Configure);

        _ = app.Services;

        var log = await capture.WaitForLogAsync(log => log.CategoryName == typeof(StartLog).FullName, Token);
        Assert.Equal(LogLevel.Information, log.LogLevel);
        Assert.Equal(AppVersion.Of(typeof(Health.HealthEndpoints).Assembly), AttributeOf(log, "Version"));
    }

    [Fact]
    public async Task Request_SendsNoQueryValuesCookiesAuthorizationOrClientAddress()
    {
        const string QueryValue = "query-value-5b2e";
        const string CookieValue = "cookie-value-8c41";
        const string AuthorizationValue = "authorization-value-0d97";
        const string ClientAddress = "203.0.113.77";
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);
        using var app = factory.WithWebHostBuilder(capture.Configure);
        var traceId = ActivityTraceId.CreateRandom();

        var context = await app.Server.SendAsync(context =>
        {
            context.Request.Headers.TraceParent = TraceParent(traceId);
            context.Request.Method = HttpMethods.Get;
            context.Request.Path = HealthResponse.Path;
            context.Request.QueryString = new QueryString($"?token={QueryValue}");
            context.Request.Headers.Cookie = $"session={CookieValue}";
            context.Request.Headers.Authorization = $"Bearer {AuthorizationValue}";
            context.Request.Headers.UserAgent = "RSipeTest/1.0";
            context.Connection.RemoteIpAddress = IPAddress.Parse(ClientAddress);
        }, Token);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        var span = await capture.WaitForSpanAsync(span => IsServerSpan(span, traceId), Token);
        Assert.Equal(HealthResponse.Path, span.GetTagItem("url.path"));
        Assert.Equal("?token=Redacted", span.GetTagItem("url.query"));
        Assert.Equal("RSipeTest/1.0", span.GetTagItem("user_agent.original"));
        var exported = capture.Spans.Snapshot().SelectMany(TagValuesOf)
            .Concat(capture.Logs.Snapshot().SelectMany(log => log.Attributes ?? []).Select(attribute => $"{attribute.Value}"))
            .Concat(capture.Logs.Snapshot().Select(log => log.FormattedMessage ?? string.Empty))
            .ToList();
        foreach (var secret in new[] { QueryValue, CookieValue, AuthorizationValue, ClientAddress })
        {
            Assert.DoesNotContain(exported, value => value.Contains(secret, StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task Request_ForTheSignInMailCheck_SpanShowsTheRouteNotTheRequestId()
    {
        const string RequestId = "request-id-3f9a1c";
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory { LoginEnabled = true };
        await factory.MigrateDatabaseAsync(Token);
        using var app = factory.WithWebHostBuilder(capture.Configure);
        var traceId = ActivityTraceId.CreateRandom();

        var context = await app.Server.SendAsync(context =>
        {
            context.Request.Headers.TraceParent = TraceParent(traceId);
            context.Request.Method = HttpMethods.Get;
            context.Request.Path = AccountPaths.CodeStatus(RequestId);
        }, Token);

        Assert.Equal(StatusCodes.Status200OK, context.Response.StatusCode);
        var span = await capture.WaitForSpanAsync(span => IsServerSpan(span, traceId), Token);
        Assert.Equal(AccountPaths.CodeStatusRoute, span.GetTagItem("url.path"));
        Assert.DoesNotContain(TagValuesOf(span), value => value.Contains(RequestId, StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Request_ForAMemberPhoto_SpanShowsTheRouteNotThePhotoName(bool small)
    {
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);
        using var app = factory.WithWebHostBuilder(capture.Configure);
        var cook = app.CreateClientFor(ShareKit.Cook);
        var recipe = await ShareKit.CreatePublishedAsync(cook);
        var photo = await cook.AddPhotoAsync(recipe.Id);
        var traceId = ActivityTraceId.CreateRandom();

        var response = await cook.SendAsync(TracedGet(PhotoPaths.Image(recipe.Id, photo.Name, small), traceId), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var span = await capture.WaitForSpanAsync(span => IsServerSpan(span, traceId), Token);
        Assert.Equal(PhotoPaths.ImageRoute + (small ? "/small" : ""), span.GetTagItem("url.path"));
        Assert.DoesNotContain(photo.Name, span.DisplayName, StringComparison.Ordinal);
        Assert.DoesNotContain(TagValuesOf(span), value => value.Contains(photo.Name, StringComparison.Ordinal));
    }

    // The request carries its own trace id, so the test finds its span among those of other tests.
    private static HttpRequestMessage TracedGet(string path, ActivityTraceId traceId)
    {
        var request = new HttpRequestMessage(HttpMethod.Get, new Uri(path, UriKind.Relative));
        request.Headers.Add("traceparent", TraceParent(traceId));
        return request;
    }

    private static string TraceParent(ActivityTraceId traceId) => $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01";

    private static bool IsServerSpan(Activity span, ActivityTraceId traceId) =>
        span.Kind == ActivityKind.Server && span.TraceId == traceId;

    private static string? QueryTextOf(Activity span) =>
        (span.GetTagItem("db.query.text") ?? span.GetTagItem("db.statement")) as string;

    private static IEnumerable<string> TagValuesOf(Activity span) =>
        span.TagObjects.Select(tag => $"{tag.Value}").Append(span.DisplayName);

    private static Dictionary<string, object?> TagsOf(ReadOnlyTagCollection tags)
    {
        var result = new Dictionary<string, object?>(StringComparer.Ordinal);
        foreach (var tag in tags)
        {
            result[tag.Key] = tag.Value;
        }

        return result;
    }
}

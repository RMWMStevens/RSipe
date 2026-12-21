using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Health;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

/// <summary>
/// The one connection state (docs/features/connection.md): a failed call (a network error, a time-out or a 503)
/// marks the app offline and starts the health checks, so a health 200 marks it online again; the browser's own
/// offline event marks it offline at once. A 4xx is an answer and does not mark it offline.
/// </summary>
public sealed class ApiStatusConnectionTests
{
    private static ApiStatus Status(HttpMessageHandler health)
    {
        var http = new HttpClient(health) { BaseAddress = new Uri("http://localhost") };
        return new ApiStatus(http, new FakeStorage(), null!, NullLogger<ApiStatus>.Instance);
    }

    // The health check never answers: the app stays offline once a report marks it.
    private sealed class SilentHandler : HttpMessageHandler
    {
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return new HttpResponseMessage(HttpStatusCode.OK);
        }
    }

    // The health check answers 200 with the health JSON.
    private sealed class HealthyHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = JsonContent.Create(new HealthResponse(HealthStatus.Ok, "1.0"), RSipeJsonContext.Default.HealthResponse),
            });
    }

    [Fact]
    public void ReportFailedCall_MarksOfflineAndRaisesChanged()
    {
        var status = Status(new SilentHandler());
        var raised = 0;
        status.Changed += () => raised++;

        status.ReportFailedCall();

        Assert.True(status.IsUnreachable);
        Assert.Equal(1, raised);
    }

    [Fact]
    public async Task ReportFailedCall_Health200MarksOnlineAgain()
    {
        var status = Status(new HealthyHandler());
        var raised = 0;
        status.Changed += () => raised++;

        status.ReportFailedCall();

        // The check the report started answers at once; wait for it, not a fixed time.
        for (var waited = 0; waited < 200 && status.IsUnreachable; waited += 10)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.False(status.IsUnreachable);
        Assert.True(raised >= 2, $"Changed raised {raised} times: offline, then online.");
    }

    [Fact]
    public async Task BrowserOffline_MarksOfflineAtOnce()
    {
        var status = Status(new SilentHandler());

        await status.OnBrowserOfflineAsync();

        Assert.True(status.IsUnreachable);
    }

    [Fact]
    public async Task Call_NetworkError_MarksOffline()
    {
        var status = Status(new SilentHandler());
        var api = new WeekApi(new HttpClient(new ThrowsHandler()) { BaseAddress = new Uri("http://localhost") }, NullLogger<WeekApi>.Instance, status);

        var result = await api.ListAsync(null, DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today));

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
        Assert.True(status.IsUnreachable);
    }

    [Fact]
    public async Task Call_503_MarksOffline()
    {
        var status = Status(new SilentHandler());
        var api = new WeekApi(new HttpClient(new FixedHandler(HttpStatusCode.ServiceUnavailable)) { BaseAddress = new Uri("http://localhost") }, NullLogger<WeekApi>.Instance, status);

        var result = await api.ListAsync(null, DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today));

        Assert.Equal(ApiOutcome.Unavailable, result.Outcome);
        Assert.True(status.IsUnreachable);
    }

    [Fact]
    public async Task Call_TimeOut_MarksOffline()
    {
        var status = Status(new SilentHandler());
        var http = new HttpClient(new SilentHandler()) { BaseAddress = new Uri("http://localhost"), Timeout = TimeSpan.FromMilliseconds(50) };
        var api = new WeekApi(http, NullLogger<WeekApi>.Instance, status);

        var result = await api.ListAsync(null, DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today));

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
        Assert.True(status.IsUnreachable);
    }

    [Fact]
    public async Task Call_400_IsAnAnswerAndDoesNotMarkOffline()
    {
        var status = Status(new SilentHandler());
        var api = new WeekApi(new HttpClient(new FixedHandler(HttpStatusCode.BadRequest)) { BaseAddress = new Uri("http://localhost") }, NullLogger<WeekApi>.Instance, status);

        var result = await api.ListAsync(null, DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today));

        Assert.Equal(ApiOutcome.Invalid, result.Outcome);
        Assert.False(status.IsUnreachable);
    }

    private sealed class ThrowsHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("No connection");
    }

    private sealed class FixedHandler(HttpStatusCode status) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status));
    }
}

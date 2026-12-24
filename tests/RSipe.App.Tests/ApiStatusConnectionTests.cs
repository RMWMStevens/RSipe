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
/// The one connection state (docs/features/connection.md): a failed call (a network error, a time-out, or a 503 or
/// another gateway error) starts a health check, and the app counts as offline only when that check fails too; a
/// health 200 marks it online again. The browser's own offline event marks it offline at once. A 4xx, a 503 with a
/// problem body and an unreadable answer start no check.
/// </summary>
public sealed class ApiStatusConnectionTests
{
    private static ApiStatus Status(HttpMessageHandler health, TestClock? clock = null)
    {
        var http = new HttpClient(health) { BaseAddress = new Uri("http://localhost") };
        return new ApiStatus(http, new FakeStorage(), null!, NullLogger<ApiStatus>.Instance, clock);
    }

    // The health check never answers.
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
            Task.FromResult(Healthy());
    }

    private static HttpResponseMessage Healthy() => new(HttpStatusCode.OK)
    {
        Content = JsonContent.Create(new HealthResponse(HealthStatus.Ok, "1.0"), RSipeJsonContext.Default.HealthResponse),
    };

    private static WeekApi Api(HttpMessageHandler calls, ApiStatus status, TimeSpan? timeout = null)
    {
        var http = new HttpClient(calls) { BaseAddress = new Uri("http://localhost"), Timeout = timeout ?? TimeSpan.FromSeconds(30) };
        return new WeekApi(http, NullLogger<WeekApi>.Instance, status);
    }

    private static Task<ApiResult<WeekMeal[]>> ListAsync(WeekApi api) =>
        api.ListAsync(null, DateOnly.FromDateTime(DateTime.Today), DateOnly.FromDateTime(DateTime.Today));

    [Fact]
    public void ReportFailedCall_AndAFailedCheck_MarksOfflineAndRaisesChanged()
    {
        var status = Status(new ThrowsHandler());
        var raised = 0;
        status.Changed += () => raised++;

        status.ReportFailedCall();

        Assert.True(status.IsUnreachable);
        Assert.Equal(1, raised);
    }

    [Fact]
    public void ReportFailedCall_BeforeTheCheckAnswers_StaysOnline()
    {
        var status = Status(new SilentHandler());

        status.ReportFailedCall();

        Assert.False(status.IsUnreachable);
    }

    // No Changed: a load that failed on a healthy server keeps its retry schedule.
    [Fact]
    public async Task ReportFailedCall_HealthyServer_RaisesNothing()
    {
        var status = Status(new HealthyHandler());
        await status.OnVisibleAsync();
        var raised = 0;
        status.Changed += () => raised++;

        status.ReportFailedCall();

        Assert.False(status.IsUnreachable);
        Assert.Equal(0, raised);
    }

    // The foreground check does raise it, so failed loads run again.
    [Fact]
    public async Task OnVisibleAsync_HealthyServer_RaisesChangedEachTime()
    {
        var status = Status(new HealthyHandler());
        var raised = 0;
        status.Changed += () => raised++;

        await status.OnVisibleAsync();
        await status.OnVisibleAsync();

        Assert.Equal(2, raised);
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
        var status = Status(new ThrowsHandler());

        var result = await ListAsync(Api(new ThrowsHandler(), status));

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
        Assert.True(status.IsUnreachable);
    }

    [Fact]
    public async Task Call_503_MarksOffline()
    {
        var status = Status(new ThrowsHandler());

        var result = await ListAsync(Api(new FixedHandler(HttpStatusCode.ServiceUnavailable), status));

        Assert.Equal(ApiOutcome.Unavailable, result.Outcome);
        Assert.True(status.IsUnreachable);
    }

    // Apache's and Cloudflare's own errors count as a 503 does. Another 5xx is an error of an app that answers.
    [Theory]
    [InlineData(502, true)]
    [InlineData(504, true)]
    [InlineData(520, true)]
    [InlineData(527, true)]
    [InlineData(530, true)]
    [InlineData(500, false)]
    [InlineData(505, false)]
    [InlineData(528, false)]
    public async Task Call_GatewayError_MarksOffline(int code, bool offline)
    {
        var status = Status(new ThrowsHandler());

        var result = await ListAsync(Api(new FixedHandler((HttpStatusCode)code), status));

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
        Assert.Equal(offline, status.IsUnreachable);
    }

    // The app answers 503 with a problem body when a mail could not be sent: the server is there.
    [Fact]
    public async Task Call_503WithProblemBody_DoesNotMarkOffline()
    {
        var status = Status(new ThrowsHandler());

        var result = await ListAsync(Api(new FixedHandler(HttpStatusCode.ServiceUnavailable, "application/problem+json"), status));

        Assert.Equal(ApiOutcome.Unavailable, result.Outcome);
        Assert.False(status.IsUnreachable);
    }

    [Fact]
    public async Task Call_UnreadableBody_DoesNotMarkOffline()
    {
        var status = Status(new ThrowsHandler());

        var result = await ListAsync(Api(new FixedHandler(HttpStatusCode.OK, "text/html"), status));

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
        Assert.False(status.IsUnreachable);
    }

    [Fact]
    public async Task OnBrowserOnlineAsync_DuringTheRetryWait_AsksAtOnce()
    {
        // The clock stands still, so the 5 s wait between two checks never ends by itself: only the
        // online event ends it early.
        var status = Status(new HealthyAfterOneHandler(), new TestClock());
        status.ReportFailedCall();
        Assert.True(status.IsUnreachable);

        await status.OnBrowserOnlineAsync();

        for (var waited = 0; waited < 10_000 && status.IsUnreachable; waited += 10)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.False(status.IsUnreachable);
    }

    [Fact]
    public async Task TryAgainAsync_WhileACheckRuns_EndsAtItsFailedAnswer()
    {
        var health = new HeldHandler();
        var status = Status(health);
        status.ReportFailedCall();

        var again = status.TryAgainAsync();
        Assert.False(again.IsCompleted);
        health.Answer.SetException(new HttpRequestException("No connection"));
        await again.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.True(status.IsUnreachable);
    }

    [Fact]
    public async Task TryAgainAsync_DuringTheRetryWait_EndsOnline()
    {
        // The clock stands still, so only the early check ends the 5 s wait.
        var status = Status(new HealthyAfterOneHandler(), new TestClock());
        status.ReportFailedCall();

        await status.TryAgainAsync().WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);

        Assert.False(status.IsUnreachable);
    }

    // The health check answers when the test does.
    private sealed class HeldHandler : HttpMessageHandler
    {
        public TaskCompletionSource<HttpResponseMessage> Answer { get; } = new();

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Answer.Task.WaitAsync(cancellationToken);
    }

    [Fact]
    public async Task Call_TimeOut_MarksOffline()
    {
        var status = Status(new ThrowsHandler());

        var result = await ListAsync(Api(new SilentHandler(), status, TimeSpan.FromMilliseconds(50)));

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
        Assert.True(status.IsUnreachable);
    }

    [Fact]
    public async Task Call_400_IsAnAnswerAndDoesNotMarkOffline()
    {
        var status = Status(new ThrowsHandler());

        var result = await ListAsync(Api(new FixedHandler(HttpStatusCode.BadRequest), status));

        Assert.Equal(ApiOutcome.Invalid, result.Outcome);
        Assert.False(status.IsUnreachable);
    }

    private sealed class ThrowsHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            throw new HttpRequestException("No connection");
    }

    private sealed class FixedHandler(HttpStatusCode status, string? contentType = null) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(status)
            {
                Content = contentType is null ? null : new StringContent("<html></html>", System.Text.Encoding.UTF8, contentType),
            });
    }

    // The first health check gets a 503, every later one the health answer.
    private sealed class HealthyAfterOneHandler : HttpMessageHandler
    {
        private int _calls;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(_calls++ == 0 ? new HttpResponseMessage(HttpStatusCode.ServiceUnavailable) : Healthy());
    }
}

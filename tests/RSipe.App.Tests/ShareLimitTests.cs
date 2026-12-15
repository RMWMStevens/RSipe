using RSipe.App.Sharing;
using RSipe.App.Tests.Support;
using RSipe.Lib.Sharing;

namespace RSipe.App.Tests;

// The per-client limits of the public page, with a clock the test moves.
public sealed class ShareLimitTests : IAsyncLifetime
{
    private const string Busy = "198.51.100.10";
    private const string Quiet = "198.51.100.20";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private string _path = "";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        var author = _app.CreateClientFor(ShareKit.Cook);
        var recipe = await ShareKit.CreatePublishedAsync(author);
        _path = ShareKit.PathOf(await author.MakeLinkAsync(recipe.Id));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<HttpResponseMessage> GetAsync(HttpClient client, string path) => client.GetAsync(path, Token);

    private static string Unknown(int number) => $"/r/{number:D22}";

    [Fact]
    public async Task Pages_AboveTheHourlyLimit_Get429WithRetryAfter_ThenWorkAgainAfterAnHour()
    {
        var busy = _app.NewClient(Busy);
        for (var i = 0; i < ShareOrchestrator.PagesPerHour; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await GetAsync(busy, _path)).StatusCode);
        }

        var refused = await GetAsync(busy, _path);

        Assert.Equal(HttpStatusCode.TooManyRequests, refused.StatusCode);
        var retryAfter = int.Parse(refused.Headers.GetValues("Retry-After").Single(), System.Globalization.CultureInfo.InvariantCulture);
        Assert.InRange(retryAfter, 1, 3600);
        Assert.Equal("no-store", refused.Headers.CacheControl?.ToString());
        var body = await refused.Content.ReadAsStringAsync(Token);
        Assert.Contains("Too many requests", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Chicken satay", body, StringComparison.Ordinal);

        // Another client key has its own count.
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(_app.NewClient(Quiet), _path)).StatusCode);

        _app.Clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(busy, _path)).StatusCode);
    }

    [Fact]
    public async Task UnknownCodes_AboveTheHourlyLimit_Get429_AlsoForARightCode()
    {
        var guesser = _app.NewClient(Busy);
        for (var i = 0; i < ShareOrchestrator.MissesPerHour; i++)
        {
            Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(guesser, Unknown(i))).StatusCode);
        }

        var next = await GetAsync(guesser, Unknown(1000));
        var right = await GetAsync(guesser, _path);

        Assert.Equal(HttpStatusCode.TooManyRequests, next.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, right.StatusCode);
        Assert.True(next.Headers.Contains("Retry-After"));
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(_app.NewClient(Quiet), _path)).StatusCode);

        _app.Clock.Advance(TimeSpan.FromHours(1) + TimeSpan.FromSeconds(1));
        Assert.Equal(HttpStatusCode.OK, (await GetAsync(guesser, _path)).StatusCode);
    }

    [Fact]
    public async Task RightCodes_DoNotCountAsUnknownCodes()
    {
        var reader = _app.NewClient(Busy);
        for (var i = 0; i < ShareOrchestrator.MissesPerHour; i++)
        {
            Assert.Equal(HttpStatusCode.OK, (await GetAsync(reader, _path)).StatusCode);
        }

        Assert.Equal(HttpStatusCode.NotFound, (await GetAsync(reader, Unknown(1))).StatusCode);
    }

    [Fact]
    public async Task OtherLimits_DoNotCountSharePages()
    {
        var reader = _app.NewClient(Busy);
        for (var i = 0; i < ShareOrchestrator.PagesPerHour; i++)
        {
            await GetAsync(reader, _path);
        }

        // The sign-in code request counts by the same client key, in its own limit.
        var code = await reader.AskCodeAsync("someone@example.com");

        Assert.NotEqual(HttpStatusCode.TooManyRequests, code.StatusCode);
    }
}

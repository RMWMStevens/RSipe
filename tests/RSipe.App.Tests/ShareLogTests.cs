using System.Diagnostics;
using Microsoft.AspNetCore.Mvc.Testing;
using RSipe.App.Tests.Support;
using RSipe.Lib.Photos;
using RSipe.Lib.Sharing;

namespace RSipe.App.Tests;

// A share code is the secret of a link: it never reaches a log, a trace or a metric.
public sealed class ShareLogTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task ShareFlow_LogsTheRecipe_NeverTheCode()
    {
        await using var app = new AppFactory();
        await app.MigrateDatabaseAsync(Token);
        var author = app.CreateClientFor(ShareKit.Cook);
        var other = app.CreateClientFor("Other cook");
        var recipe = await ShareKit.CreatePublishedAsync(author);
        var codes = new List<string>();

        var first = await author.MakeLinkAsync(recipe.Id);
        codes.Add(ShareKit.CodeOf(first));
        await other.SetShowAuthorAsync(recipe.Id, false);
        await app.Visitor().GetAsync(ShareKit.PathOf(first), Token);
        await app.Visitor().GetAsync("/r/" + new string('z', 22), Token);
        var second = await author.RenewShareAsync(recipe.Id);
        codes.Add(ShareKit.CodeOf(await ShareKit.ReadLinkAsync(second)));
        await app.Visitor().GetAsync(ShareKit.PathOf(first), Token);
        await author.StopShareAsync(recipe.Id);
        await author.MakeShareAsync(recipe.Id);
        await author.GetShareAsync(recipe.Id);
        await app.Visitor().GetAsync("/r/" + new string('y', 22), Token);

        var lines = app.Logs.Lines;
        foreach (var text in new[] { $"Recipe {recipe.Id}: share link make done", "share link switch done", "share link renew done", "share link stop done", "Share page: unknown or stopped code" })
        {
            Assert.Contains(lines, line => line.Contains(text, StringComparison.Ordinal));
        }
        foreach (var secret in codes.Concat([new string('z', 22), new string('y', 22), "/r/"]))
        {
            Assert.DoesNotContain(lines, line => line.Contains(secret, StringComparison.Ordinal));
        }
    }

    [Fact]
    public async Task LimitHit_LogsNoCodeAndNoAddress()
    {
        await using var app = new AppFactory { LoginEnabled = true };
        await app.MigrateDatabaseAsync(Token);
        var visitor = app.NewClient("198.51.100.77");
        var guess = "/r/" + new string('q', 22);

        for (var i = 0; i <= RSipe.App.Sharing.ShareOrchestrator.MissesPerHour; i++)
        {
            await visitor.GetAsync(guess, Token);
        }

        var lines = app.Logs.Lines;
        Assert.Contains(lines, line => line.Contains("Share page: limit reached", StringComparison.Ordinal));
        Assert.DoesNotContain(lines, line => line.Contains("qqqqq", StringComparison.Ordinal) || line.Contains("198.51.100.77", StringComparison.Ordinal));
    }

    [Fact]
    public Task Trace_OfAShareRequest_NamesTheRouteNotTheCode() => AssertTraceNamesTheRouteAsync(withPhoto: false);

    [Fact]
    public Task Trace_OfAPhotoRequest_NamesTheRouteNotTheCodeNorThePhoto() => AssertTraceNamesTheRouteAsync(withPhoto: true);

    private static async Task AssertTraceNamesTheRouteAsync(bool withPhoto)
    {
        var capture = new TelemetryCapture();
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);
        var author = factory.CreateClientFor(ShareKit.Cook);
        var recipe = await ShareKit.CreatePublishedAsync(author);
        var photo = withPhoto ? await author.AddPhotoAsync(recipe.Id) : null;
        var link = await author.MakeLinkAsync(recipe.Id);
        var code = ShareKit.CodeOf(link);
        var path = photo is null ? ShareKit.PathOf(link) : PhotoPaths.Shared(code, photo.Name);
        using var app = factory.WithWebHostBuilder(capture.Configure);
        var traceId = ActivityTraceId.CreateRandom();
        var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add("traceparent", $"00-{traceId}-{ActivitySpanId.CreateRandom()}-01");

        var response = await app.CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }).SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var span = await capture.WaitForSpanAsync(span => span.TraceId == traceId && span.Kind == ActivityKind.Server, Token);
        var route = photo is null ? SharePaths.PublicRoute : PhotoPaths.SharedRoute;
        Assert.Equal(route, span.GetTagItem("url.path"));
        // The route is the template of the endpoint, so it holds no secret either.
        Assert.Equal(route, span.GetTagItem("http.route"));
        string[] secrets = photo is null ? [code] : [code, photo.Name];
        foreach (var secret in secrets)
        {
            Assert.DoesNotContain(secret, span.DisplayName, StringComparison.Ordinal);
            foreach (var tag in span.TagObjects)
            {
                Assert.DoesNotContain(secret, tag.Value?.ToString() ?? "", StringComparison.Ordinal);
            }
            foreach (var log in capture.Logs.Snapshot())
            {
                Assert.DoesNotContain(secret, $"{log.FormattedMessage} {string.Join(" ", log.Attributes?.Select(a => a.Value) ?? [])}", StringComparison.Ordinal);
            }
        }
    }
}

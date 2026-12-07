using System.Net.Http.Headers;
using RSipe.App.Security;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

public sealed class ClientHostingTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private const string BaseHref = "<base href=\"/app/\">";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("/app/")]
    [InlineData("/app/start-times")]
    [InlineData("/app/some/deep/link")]
    public async Task ClientPath_ReturnsClientIndexWithNoCache(string path)
    {
        var response = await factory.CreateClient().GetAsync(new Uri(path, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        Assert.Contains(BaseHref, await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
        Assert.True(response.Headers.CacheControl?.NoCache, $"Cache-Control: {response.Headers.CacheControl}");
    }

    [Theory]
    [InlineData("/app/_framework/does-not-exist.js")]
    [InlineData("/app/css/does-not-exist.css")]
    public async Task MissingClientFile_Returns404(string path)
    {
        var response = await factory.CreateClient().GetAsync(new Uri(path, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("/app/index.html")]
    [InlineData("/app/service-worker.js")]
    [InlineData("/app/service-worker-assets.js")]
    [InlineData("/app/manifest.webmanifest")]
    public async Task FileWithoutFingerprint_HasNoCache(string path)
    {
        var response = await factory.CreateClient().GetAsync(new Uri(path, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.True(response.Headers.CacheControl?.NoCache, $"Cache-Control: {response.Headers.CacheControl}");
    }

    [Theory]
    [InlineData("/app/", SecurityHeadersMiddleware.AppContentSecurityPolicy)]
    [InlineData("/app/start-times", SecurityHeadersMiddleware.AppContentSecurityPolicy)]
    [InlineData("/app/js/app.js", SecurityHeadersMiddleware.AppContentSecurityPolicy)]
    [InlineData("/", SecurityHeadersMiddleware.PageContentSecurityPolicy)]
    [InlineData("/apple", SecurityHeadersMiddleware.PageContentSecurityPolicy)]
    public async Task Response_HasContentSecurityPolicyForItsPath(string path, string expected)
    {
        var response = await factory.CreateClient().GetAsync(new Uri(path, UriKind.Relative), Token);

        Assert.Equal(expected, Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
    }

    // A build writes only .gz copies; the check of the publish covers br.
    [Fact]
    public async Task FrameworkFile_WithAcceptEncoding_ComesBackCompressed()
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, "/app/_framework/blazor.webassembly.js");
        request.Headers.AcceptEncoding.Add(new StringWithQualityHeaderValue("gzip"));

        var response = await factory.CreateClient().SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("gzip", Assert.Single(response.Content.Headers.ContentEncoding));
    }
}

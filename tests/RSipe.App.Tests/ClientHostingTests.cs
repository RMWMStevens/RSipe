using System.Net.Http.Headers;
using Microsoft.AspNetCore.Mvc.Testing;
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

    // UseDefaultFiles sends this redirect, as an absolute URL built from the Host header.
    [Fact]
    public async Task BasePathWithoutSlash_RedirectsToBasePathWithSlash()
    {
        var client = factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false });

        var response = await client.GetAsync(new Uri("/app", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.MovedPermanently, response.StatusCode);
        Assert.Equal(new Uri("http://localhost/app/"), response.Headers.Location);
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

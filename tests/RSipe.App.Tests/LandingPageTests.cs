using RSipe.App.Security;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

public sealed class LandingPageTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Root_ReturnsLandingPageWithoutNoIndex()
    {
        var response = await factory.CreateClient().GetAsync(new Uri("/", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        var html = await response.Content.ReadAsStringAsync(Token);
        Assert.Contains("RSipe komt eraan", html, StringComparison.Ordinal);
        Assert.Contains("RSipe is coming soon", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.False(response.Headers.Contains("X-Robots-Tag"));
    }

    [Theory]
    [InlineData("/index.html")]
    [InlineData("/css/landing.css")]
    [InlineData("/api/v1/health")]
    [InlineData("/does-not-exist")]
    public async Task OtherPath_HasNoIndex(string path)
    {
        var response = await factory.CreateClient().GetAsync(new Uri(path, UriKind.Relative), Token);

        Assert.Equal(SecurityHeadersMiddleware.NoIndex, Assert.Single(response.Headers.GetValues("X-Robots-Tag")));
    }
}

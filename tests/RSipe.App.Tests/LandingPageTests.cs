using RSipe.App.Security;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

public sealed class LandingPageTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private const string Dutch = "RSipe komt eraan";
    private const string English = "RSipe is coming soon";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Theory]
    [InlineData("nl-NL", "nl")]
    [InlineData("nl", "nl")]
    [InlineData("nl-BE,en;q=0.9", "nl")]
    [InlineData("en;q=0.8, nl", "nl")]
    [InlineData("de-DE,nl;q=0.7,en;q=0.5", "nl")]
    [InlineData("en-US", "en")]
    [InlineData("en, nl", "en")]
    [InlineData("nl;q=0, en", "en")]
    [InlineData("de-DE", "en")]
    [InlineData("@@@", "en")]
    [InlineData(null, "en")]
    public async Task Root_ShowsTheBrowsersLanguage(string? acceptLanguage, string language)
    {
        var response = await GetRootAsync(acceptLanguage);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        var html = await response.Content.ReadAsStringAsync(Token);
        Assert.Contains($"<html lang=\"{language}\">", html, StringComparison.Ordinal);
        Assert.Contains(language == "nl" ? Dutch : English, html, StringComparison.Ordinal);
        Assert.DoesNotContain(language == "nl" ? English : Dutch, html, StringComparison.Ordinal);
        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
    }

    [Theory]
    [InlineData("nl-NL")]
    [InlineData("en-US")]
    public async Task Root_IsIndexableAndVariesByLanguage(string acceptLanguage)
    {
        var response = await GetRootAsync(acceptLanguage);

        Assert.False(response.Headers.Contains("X-Robots-Tag"));
        Assert.Contains("Accept-Language", response.Headers.Vary);
        Assert.Contains("Accept-Encoding", response.Headers.Vary);
        Assert.Equal(SecurityHeadersMiddleware.PageContentSecurityPolicy, Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
    }

    [Fact]
    public async Task Root_HasTheSameCachingInBothLanguages()
    {
        var dutch = await GetRootAsync("nl-NL");
        var english = await GetRootAsync("en-US");

        Assert.NotNull(dutch.Headers.CacheControl);
        Assert.Equal(english.Headers.CacheControl, dutch.Headers.CacheControl);
        Assert.NotEqual(english.Headers.ETag, dutch.Headers.ETag);
    }

    [Theory]
    [InlineData("/index.html")]
    [InlineData("/index.nl.html")]
    [InlineData("/css/landing.css")]
    [InlineData("/api/v1/health")]
    [InlineData("/does-not-exist")]
    public async Task OtherPath_HasNoIndex(string path)
    {
        var response = await factory.CreateClient().GetAsync(new Uri(path, UriKind.Relative), Token);

        Assert.Equal(SecurityHeadersMiddleware.NoIndex, Assert.Single(response.Headers.GetValues("X-Robots-Tag")));
    }

    private async Task<HttpResponseMessage> GetRootAsync(string? acceptLanguage)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, new Uri("/", UriKind.Relative));
        if (acceptLanguage is not null)
        {
            request.Headers.TryAddWithoutValidation("Accept-Language", acceptLanguage);
        }

        return await factory.CreateClient().SendAsync(request, Token);
    }
}

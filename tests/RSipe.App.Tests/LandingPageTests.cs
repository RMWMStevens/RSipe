using RSipe.App.Security;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

public sealed class LandingPageTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private const string Dutch = "Recepten voor familie en vrienden";
    private const string English = "Recipes for family and friends";
    private const string LandingScript = "<script src=\"/js/landing.js\"></script>";
    private const string JoinScript = "<script src=\"/js/join.js\" defer></script>";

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
        // Two scripts, both from the site: the page's CSP allows no inline script. The form's script does not hold up the page.
        Assert.Equal(2, CountOf("<script", html));
        Assert.Contains(LandingScript, html, StringComparison.Ordinal);
        Assert.Contains(JoinScript, html, StringComparison.Ordinal);
    }

    // The request to join: its own section after "What it looks like", with a link to it at the top. Without the script
    // css/landing.css hides both and keeps the sentence about asking. No input has a name, so a plain submit sends nothing.
    [Theory]
    [InlineData("nl-NL", "Vraag of je mee mag doen", "Vraag degene die RSipe voor je familie beheert")]
    [InlineData("en-US", "Ask to join", "Ask the person who runs RSipe for your family")]
    public async Task Root_HasTheFormToAskToJoin_AfterThePictures(string acceptLanguage, string ask, string withoutScript)
    {
        var html = await (await GetRootAsync(acceptLanguage)).Content.ReadAsStringAsync(Token);

        Assert.Contains($"<a href=\"#join\">{ask}</a>", html, StringComparison.Ordinal);
        Assert.Contains(withoutScript, html, StringComparison.Ordinal);
        var section = html.IndexOf("<section class=\"join\" id=\"join\"", StringComparison.Ordinal);
        Assert.True(section > html.IndexOf("class=\"features", StringComparison.Ordinal), "The form comes after the pictures.");
        var form = html[section..html.IndexOf("</form>", section, StringComparison.Ordinal)];
        Assert.Contains("novalidate", form, StringComparison.Ordinal);
        Assert.DoesNotContain(" name=", form, StringComparison.Ordinal);
        Assert.Contains("maxlength=\"80\"", form, StringComparison.Ordinal);
        Assert.Contains("maxlength=\"300\"", form, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Stylesheet_HidesTheFormWithoutItsScript()
    {
        var css = await factory.CreateClient().GetStringAsync(new Uri("/css/landing.css", UriKind.Relative), Token);

        Assert.Contains(".join,\n.join-on,\n[data-join] .join-off {\n    display: none;\n}", css.ReplaceLineEndings("\n"), StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("nl-NL", new[] { "Zet op beginscherm", "Open als webapp", "Voeg toe", "Toon meer" })]
    [InlineData("en-US", new[] { "Add to Home Screen", "Open as Web App", "Add", "View More" })]
    public async Task Root_HasEveryViewInBothLanguages(string acceptLanguage, string[] appleLabels)
    {
        var html = await (await GetRootAsync(acceptLanguage)).Content.ReadAsStringAsync(Token);

        foreach (var view in new[] { "android-install", "android-menu", "ios", "pc" })
        {
            Assert.Equal(1, CountOf($"<section data-view=\"{view}\"", html));
        }

        Assert.Contains("<link rel=\"manifest\" href=\"/app/manifest.webmanifest\">", html, StringComparison.Ordinal);
        Assert.Contains("<link rel=\"apple-touch-icon\" href=\"/app/icons/rsipe-logo-192.png\">", html, StringComparison.Ordinal);
        foreach (var label in appleLabels)
        {
            Assert.Contains($"<strong>{label}</strong>", html, StringComparison.Ordinal);
        }

        // The page's CSP blocks inline styles.
        Assert.DoesNotContain(" style=", html, StringComparison.OrdinalIgnoreCase);
    }

    // R6 of "App without browser toolbars": the Android steps warn against a plain shortcut, which opens a browser tab with the address bar.
    [Theory]
    [InlineData("nl-NL", "Niet <strong>Snelkoppeling maken</strong>", "klein browserlogo")]
    [InlineData("en-US", "Not <strong>Create shortcut</strong>", "small browser logo")]
    public async Task Root_AndroidSteps_WarnAgainstAShortcut(string acceptLanguage, string notThis, string logoNote)
    {
        var html = await (await GetRootAsync(acceptLanguage)).Content.ReadAsStringAsync(Token);
        var steps = html[html.IndexOf("<section data-view=\"android-menu\"", StringComparison.Ordinal)..];
        steps = steps[..steps.IndexOf("</section>", StringComparison.Ordinal)];

        Assert.Contains(notThis, steps, StringComparison.Ordinal);
        Assert.Contains(logoNote, steps, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Stylesheet_ButtonSelectsNoTextAndPaintsNoTapBox()
    {
        var client = factory.CreateClient();

        var css = await client.GetStringAsync(new Uri("/css/landing.css", UriKind.Relative), Token);

        var rule = css[css.IndexOf("\n.button {", StringComparison.Ordinal)..];
        rule = rule[..rule.IndexOf('}', StringComparison.Ordinal)];
        Assert.Contains("user-select: none;", rule, StringComparison.Ordinal);
        Assert.Contains("-webkit-tap-highlight-color: transparent;", rule, StringComparison.Ordinal);
        Assert.Contains("-webkit-touch-callout: none;", rule, StringComparison.Ordinal);
    }

    [Fact]
    public async Task LandingScript_IsCachedLikeTheStylesheet()
    {
        var client = factory.CreateClient();

        var script = await client.GetAsync(new Uri("/js/landing.js", UriKind.Relative), Token);
        var stylesheet = await client.GetAsync(new Uri("/css/landing.css", UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.OK, script.StatusCode);
        Assert.Equal("text/javascript", script.Content.Headers.ContentType?.MediaType);
        Assert.NotNull(script.Headers.CacheControl);
        Assert.Equal(stylesheet.Headers.CacheControl, script.Headers.CacheControl);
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
        Assert.Equal(SecurityHeadersMiddleware.LandingContentSecurityPolicy, Assert.Single(response.Headers.GetValues("Content-Security-Policy")));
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
    [InlineData("/js/landing.js")]
    [InlineData("/api/v1/health")]
    [InlineData("/api/v1/recipes")]
    [InlineData("/app/")]
    [InlineData("/app/recipes/1")]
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

    private static int CountOf(string value, string html) => html.Split(value).Length - 1;
}

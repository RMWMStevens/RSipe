using RSipe.App.Security;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

// The public page at /r/{code}: its preview tags, its headers, the answer for an unknown code, and the methods it takes.
public sealed class SharePageHeadTests : SharePageBase
{
    [Fact]
    public async Task Page_HasThePreviewTags()
    {
        var html = await PageAsync();

        Assert.Contains("<title>Chicken satay with rice · RSipe</title>", html, StringComparison.Ordinal);
        Assert.Equal("Sweet and spicy chicken with a quick peanut sauce.", ShareKit.Meta(html, "description"));
        Assert.Equal("Chicken satay with rice", ShareKit.Meta(html, "og:title"));
        Assert.Equal("Sweet and spicy chicken with a quick peanut sauce.", ShareKit.Meta(html, "og:description"));
        Assert.Equal("http://localhost/app/icons/rsipe-logo-512.png", ShareKit.Meta(html, "og:image"));
        Assert.Equal(_link.Url, ShareKit.Meta(html, "og:url"));
        Assert.Equal("article", ShareKit.Meta(html, "og:type"));
        Assert.Equal("RSipe", ShareKit.Meta(html, "og:site_name"));
        Assert.Equal("summary", ShareKit.Meta(html, "twitter:card"));
    }

    [Fact]
    public async Task Page_WithoutADescription_DescribesTheRecipeByItsFacts()
    {
        var plain = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Plain", description: null));
        var link = await _author.MakeLinkAsync(plain.Id);

        var html = await _app.Visitor().GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        Assert.Equal("Dinner, Lunch · Ready in 40 min · Serves 4 people", ShareKit.Meta(html, "description"));
        Assert.Equal(ShareKit.Meta(html, "description"), ShareKit.Meta(html, "og:description"));
    }

    [Fact]
    public async Task Page_WithALongDescription_CutsThePreviewText()
    {
        var long_ = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Long", description: string.Join(' ', Enumerable.Repeat("word", 80))));
        var link = await _author.MakeLinkAsync(long_.Id);

        var html = await _app.Visitor().GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        var description = ShareKit.Meta(html, "og:description")!;
        Assert.True(description.Length <= 200, description.Length.ToString());
        Assert.EndsWith("…", description, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WithAnEmojiAtTheCut_DoesNotSplitIt()
    {
        // The emoji is two UTF-16 units, at positions 198 and 199: a cut after 199 units would keep half of it.
        var description = new string('a', 198) + "😀" + new string('b', 50);
        var recipe = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Emoji", description: description));
        var link = await _author.MakeLinkAsync(recipe.Id);

        var html = await _app.Visitor().GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        var preview = ShareKit.Meta(html, "og:description")!;
        Assert.DoesNotContain('�', preview);
        Assert.All(preview, character => Assert.False(char.IsSurrogate(character)));
        Assert.EndsWith("…", preview, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_IsNotForSearchEngines()
    {
        var response = await _app.Visitor().GetAsync(ShareKit.PathOf(_link), Token);
        var html = await response.Content.ReadAsStringAsync(Token);

        Assert.Equal(SecurityHeadersMiddleware.NoIndex, response.Headers.GetValues("X-Robots-Tag").Single());
        Assert.Equal("noindex", ShareKit.Meta(html, "robots"));
        // A crawler that may not fetch a page never sees its noindex, so robots.txt holds no rule for /r/.
        var robots = await _app.Visitor().GetAsync("/robots.txt", Token);
        Assert.DoesNotContain("/r/", await robots.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_HasThePagePolicyAndNoStore_AlsoWhenTheLinkIsUnknown()
    {
        foreach (var path in new[] { ShareKit.PathOf(_link), "/r/" + new string('a', 22), "/r/short" })
        {
            var response = await _app.Visitor().GetAsync(path, Token);

            Assert.Equal(SecurityHeadersMiddleware.PageContentSecurityPolicy, response.Headers.GetValues("Content-Security-Policy").Single());
            Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
            Assert.Equal("no-referrer", response.Headers.GetValues("Referrer-Policy").Single());
        }
    }

    [Fact]
    public async Task Page_OfAStoppedOrUnknownCode_Is404WithTheSameBody()
    {
        var stopped = ShareKit.PathOf(_link);
        await _author.StopShareAsync(_recipe.Id);

        var stoppedResponse = await _app.Visitor().GetAsync(stopped, Token);
        var unknownResponse = await _app.Visitor().GetAsync("/r/" + new string('b', 22), Token);
        var shortResponse = await _app.Visitor().GetAsync("/r/x", Token);

        Assert.Equal(HttpStatusCode.NotFound, stoppedResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, unknownResponse.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, shortResponse.StatusCode);
        var stoppedHtml = await stoppedResponse.Content.ReadAsStringAsync(Token);
        Assert.Equal(stoppedHtml, await unknownResponse.Content.ReadAsStringAsync(Token));
        Assert.Equal(stoppedHtml, await shortResponse.Content.ReadAsStringAsync(Token));
        Assert.Contains("This link no longer works", stoppedHtml, StringComparison.Ordinal);
        Assert.DoesNotContain("Chicken satay", stoppedHtml, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_OfAStoppedCode_IsInDutchForADutchBrowser()
    {
        await _author.StopShareAsync(_recipe.Id);

        var response = await _app.Visitor("nl").GetAsync("/r/" + new string('c', 22), Token);
        var html = await response.Content.ReadAsStringAsync(Token);

        Assert.Contains("Deze link werkt niet meer", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_AnswersHead()
    {
        var response = await _app.Visitor().SendAsync(new HttpRequestMessage(HttpMethod.Head, ShareKit.PathOf(_link)), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("no-store", response.Headers.CacheControl?.ToString());
    }

    [Fact]
    public async Task Page_Post_Returns405()
    {
        var response = await _app.Visitor().PostAsync(ShareKit.PathOf(_link), content: null, Token);

        Assert.Equal(HttpStatusCode.MethodNotAllowed, response.StatusCode);
    }

    [Fact]
    public async Task Stylesheet_IsServedFromAFile()
    {
        var response = await _app.Visitor().GetAsync("/css/share.css", Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/css", response.Content.Headers.ContentType?.MediaType);
    }
}

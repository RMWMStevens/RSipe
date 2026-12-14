using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Security;
using RSipe.App.Tests.Support;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;

namespace RSipe.App.Tests;

// The public page at /r/{code}: what it shows, who sees it, and its tags and headers.
public sealed partial class SharePageTests : IAsyncLifetime
{
    private readonly AppFactory _app = new();
    private HttpClient _author = null!;
    private RecipeDetails _recipe = null!;
    private ShareLinkInfo _link = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _author = _app.CreateClientFor(ShareKit.Cook);
        _recipe = await ShareKit.CreatePublishedAsync(_author);
        _link = await _author.MakeLinkAsync(_recipe.Id);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task<string> PageAsync(string? language = null) =>
        await _app.Visitor(language).GetStringAsync(new Uri(ShareKit.PathOf(_link), UriKind.Relative), Token);

    [Fact]
    public async Task Page_WithoutAccountOrCookie_ShowsTheRecipeAsWritten()
    {
        var response = await _app.Visitor().GetAsync(ShareKit.PathOf(_link), Token);
        var html = await response.Content.ReadAsStringAsync(Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html; charset=utf-8", response.Content.Headers.ContentType?.ToString());
        Assert.Contains("<h1>Chicken satay with rice</h1>", html, StringComparison.Ordinal);
        Assert.Contains("Sweet and spicy chicken with a quick peanut sauce.", html, StringComparison.Ordinal);
        Assert.Contains("<dt>Types</dt><dd>Dinner, Lunch</dd>", html, StringComparison.Ordinal);
        Assert.Contains("<dt>Ready in</dt><dd>40 min</dd>", html, StringComparison.Ordinal);
        Assert.Contains("<dt>Serves</dt><dd>4 people</dd>", html, StringComparison.Ordinal);
        Assert.Contains("<strong class=\"amount\">600 g</strong> ", html, StringComparison.Ordinal);
        Assert.Contains(", <span class=\"note\">in cubes</span>", html, StringComparison.Ordinal);
        Assert.Contains("<strong class=\"amount\">3 tbsp</strong> ", html, StringComparison.Ordinal);
        Assert.Contains("<h3>For the sauce</h3>", html, StringComparison.Ordinal);
        Assert.Contains("<h3>Prep</h3>", html, StringComparison.Ordinal);
        Assert.Contains("<h3>Cook</h3>", html, StringComparison.Ordinal);
        Assert.Contains("<ol class=\"step-list\" start=\"1\">", html, StringComparison.Ordinal);
        Assert.Contains("<ol class=\"step-list\" start=\"2\">", html, StringComparison.Ordinal);
        Assert.Contains("Mix the chicken thigh with the ketjap manis. <span class=\"note\">· 15 min</span>", html, StringComparison.Ordinal);
        Assert.Contains("href=\"https://example.com/satay\"", html, StringComparison.Ordinal);
        Assert.Contains("Satay Corner", html, StringComparison.Ordinal);
        Assert.Contains("Shared from RSipe", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_OfARecipeWithVariations_ShowsTheStepsAsWritten_AndNoVariation()
    {
        var vegan = new RecipeVariationSave(
            "Vegan",
            [new RecipeVariationChangeSave(VariationChangeKind.Replace, 0, new RecipeIngredientSave(600m, Unit.Gram, null, "tofu", "en", null, null, false))],
            [new RecipeVariationStep("Marinate the tofu with the ketjap manis.", 15, true, 0, null)],
            VariationCode.Vegan);
        var recipe = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Satay with variations") with { Variations = [vegan] });
        Assert.Single(recipe.Variations);
        var link = await _author.MakeLinkAsync(recipe.Id);

        var html = await _app.Visitor().GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        Assert.Contains("Mix the chicken thigh with the ketjap manis. <span class=\"note\">· 15 min</span>", html, StringComparison.Ordinal);
        Assert.Contains("Cook the rice with the onion and the salt.", html, StringComparison.Ordinal);
        Assert.DoesNotContain("tofu", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Vegan", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_ShowsTheDietAndAllergenRow_InEnglish()
    {
        var html = await PageAsync();

        // The satay holds chicken thigh (meat), and kecap manis (gluten, soybeans).
        Assert.Contains("<div class=\"label-row\" role=\"group\" aria-label=\"Diet and allergens\">", html, StringComparison.Ordinal);
        Assert.Matches("<li class=\"label-chip label-diet\"><svg [^>]*aria-hidden=\"true\"><path d=\"[^\"]+\"/></svg> Meat</li>", html);
        Assert.Matches("<li class=\"label-chip\"><svg [^>]*aria-hidden=\"true\"><path d=\"[^\"]+\"/></svg> Gluten</li>", html);
        Assert.Matches("<li class=\"label-chip\"><svg [^>]*aria-hidden=\"true\"><path d=\"[^\"]+\"/></svg> Soybeans</li>", html);
        Assert.DoesNotContain("Not known yet", html, StringComparison.Ordinal);
        Assert.DoesNotContain("No allergens listed", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_ShowsTheDietAndAllergenRow_InDutch()
    {
        var html = await PageAsync("nl");

        Assert.Contains("aria-label=\"Dieet en allergenen\"", html, StringComparison.Ordinal);
        Assert.Contains(" Vlees</li>", html, StringComparison.Ordinal);
        Assert.Contains(" Soja</li>", html, StringComparison.Ordinal);
        Assert.Contains(" Gluten</li>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_OfARecipeWithAnIngredientOfUnknownLabels_NamesItAndShowsNoDiet()
    {
        var save = ShareKit.Satay("Dragon fruit onions") with
        {
            Ingredients =
            [
                new RecipeIngredientSave(1m, Unit.Piece, null, "onion", "en", null, null, false),
                new RecipeIngredientSave(2m, Unit.Gram, null, "dragon fruit powder", "en", null, null, false),
            ],
            Steps = [new RecipeStep("Cook the onion with the dragon fruit powder.", null, false)],
        };
        var recipe = await ShareKit.CreatePublishedAsync(_author, save);
        var link = await _author.MakeLinkAsync(recipe.Id);

        var html = await _app.Visitor().GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        Assert.Contains("<p class=\"note label-unknown\">Not known yet: dragon fruit powder</p>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("label-diet", html, StringComparison.Ordinal);
        Assert.DoesNotContain("<ul class=\"label-chips\">", html, StringComparison.Ordinal);
        Assert.DoesNotContain("No allergens listed", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_OfAVeganRecipeWithNoAllergens_SaysSo()
    {
        var save = ShareKit.Satay("Onions and salt") with
        {
            Ingredients =
            [
                new RecipeIngredientSave(1m, Unit.Piece, null, "onion", "en", null, null, false),
                new RecipeIngredientSave(null, Unit.None, null, "salt", "en", null, null, false),
            ],
            Steps = [new RecipeStep("Cook the onion with the salt.", null, false)],
        };
        var recipe = await ShareKit.CreatePublishedAsync(_author, save);
        var link = await _author.MakeLinkAsync(recipe.Id);

        var html = await _app.Visitor().GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        Assert.Contains(" Vegan</li>", html, StringComparison.Ordinal);
        Assert.Contains("<li class=\"label-chip label-none\">No allergens listed</li>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Not known yet", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WithLoginOff_Works()
    {
        // _app has no login setting: the page and its limits need none.
        Assert.Equal(HttpStatusCode.OK, (await _app.Visitor().GetAsync(ShareKit.PathOf(_link), Token)).StatusCode);
    }

    [Fact]
    public async Task Page_LoadsNoScriptAndHoldsNoAppEditOrRecipeLink()
    {
        var html = await PageAsync();

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("style=", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("<style", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("onclick", html, StringComparison.OrdinalIgnoreCase);
        // Its links are the stylesheet, the icon and the source's own link: none to the app or an edit page.
        Assert.Equal(
            ["/app/icons/rsipe-logo-192.png", "/css/share.css", "https://example.com/satay"],
            Hrefs(html).Order(StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain($"/recipes/{_recipe.Id}", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_ForABrowserThatPrefersDutch_IsInDutch()
    {
        var html = await PageAsync("nl");

        Assert.Contains("<html lang=\"nl\">", html, StringComparison.Ordinal);
        Assert.Contains("Ingrediënten", html, StringComparison.Ordinal);
        Assert.Contains("Voorbereiden", html, StringComparison.Ordinal);
        Assert.Contains("Stappen", html, StringComparison.Ordinal);
        Assert.Contains("<dt>Soorten</dt><dd>Diner, Lunch</dd>", html, StringComparison.Ordinal);
        Assert.Contains("<dt>Voor</dt><dd>4 personen</dd>", html, StringComparison.Ordinal);
        Assert.Contains("<strong class=\"amount\">3 el</strong> ", html, StringComparison.Ordinal);
        Assert.DoesNotContain(">Ingredients<", html, StringComparison.Ordinal);
        // The ingredient names follow the language too: the seed list names "chicken thigh" in Dutch.
        Assert.DoesNotContain("chicken thigh,", html, StringComparison.Ordinal);
    }

    // WCAG 3.1.2: the recipe's own text says its language when that is not the page's. The labels stay in the page's language.
    [Theory]
    [InlineData("en", "nl", true)]
    [InlineData("nl", "nl", false)]
    [InlineData(null, "nl", false)]
    [InlineData("nl", "en", true)]
    public async Task Page_RecipeTextInAnotherLanguage_CarriesALangAttribute(string? written, string reader, bool marked)
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay(language: written));
        var link = await _author.MakeLinkAsync(recipe.Id);

        var html = await _app.Visitor(reader).GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        Assert.Equal(marked, html.Contains($"<h1 lang=\"{written}\">", StringComparison.Ordinal));
        Assert.Equal(marked, html.Contains($"<span lang=\"{written}\">Mix the chicken thigh", StringComparison.Ordinal));
        Assert.Equal(marked, html.Contains($"<span class=\"note\" lang=\"{written}\">in cubes</span>", StringComparison.Ordinal));
        Assert.Equal(marked, html.Contains($"<h3 lang=\"{written}\">For the sauce</h3>", StringComparison.Ordinal));
        Assert.Contains($"<html lang=\"{reader}\">", html, StringComparison.Ordinal);
        // The duration is in the page's language: it stays outside the step's span.
        Assert.Contains(marked ? "manis.</span> <span class=\"note\">· 15" : "manis. <span class=\"note\">· 15", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WithNoLanguageOrAnotherOne_IsInEnglish()
    {
        Assert.Contains("<html lang=\"en\">", await PageAsync(), StringComparison.Ordinal);
        Assert.Contains("<html lang=\"en\">", await PageAsync("de"), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WithTheAuthorSwitchOn_NamesTheAuthor_AndOffNamesNobody()
    {
        Assert.Contains($"adapted by {ShareKit.Cook}", await PageAsync(), StringComparison.Ordinal);

        await _author.SetShowAuthorAsync(_recipe.Id, false);

        var hidden = await PageAsync();
        Assert.DoesNotContain(ShareKit.Cook, hidden, StringComparison.Ordinal);
        Assert.DoesNotContain("adapted by", hidden, StringComparison.Ordinal);
        Assert.Contains("Satay Corner", hidden, StringComparison.Ordinal);

        await _author.SetShowAuthorAsync(_recipe.Id, true);
        Assert.Contains($"adapted by {ShareKit.Cook}", await PageAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WhenTheAuthorLeft_NamesNobody_EvenWithTheSwitchOn()
    {
        await _app.WithDatabaseAsync(async database =>
        {
            var user = await database.Users.SingleAsync(u => u.DisplayName == ShareKit.Cook, Token);
            user.DisplayName = "";
            user.Email = null;
            user.LeftAt = DateTime.UtcNow;
            await database.SaveChangesAsync(Token);
            return 0;
        });

        var html = await PageAsync();

        Assert.Contains("<h1>Chicken satay with rice</h1>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("By ", html, StringComparison.Ordinal);
        Assert.DoesNotContain("adapted by", html, StringComparison.Ordinal);
        Assert.DoesNotContain("former member", html, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("oud-lid", html, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Page_OfAnOwnRecipe_ShowsNoSourceBadge()
    {
        var own = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Own soup", SourceKind.Own, description: null));
        var link = await _author.MakeLinkAsync(own.Id);

        var html = await _app.Visitor().GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        Assert.DoesNotContain("source-badge", html, StringComparison.Ordinal);
        Assert.Contains($"By {ShareKit.Cook}", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_ShowsTheRecipeAsItIsNow()
    {
        var edited = ShareKit.Satay("Chicken satay, new name") with { Version = _recipe.Version };

        var saved = await _author.PutAsync(RecipePaths.Recipe(_recipe.Id), JsonContent.Create(edited, RSipe.Lib.RSipeJsonContext.Default.RecipeSave), Token);

        Assert.Equal(HttpStatusCode.OK, saved.StatusCode);
        Assert.Contains("<h1>Chicken satay, new name</h1>", await PageAsync(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_EncodesTextFromTheRecipe()
    {
        var name = "<script>alert('x')</script> & \"soup\"";
        var tricky = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay(name, description: "<img src=x onerror=alert(1)>"));
        var link = await _author.MakeLinkAsync(tricky.Id);

        var html = await _app.Visitor().GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        Assert.DoesNotContain("<script", html, StringComparison.OrdinalIgnoreCase);
        // The page's own <img> is the logo in the header; the one in the description stays text.
        Assert.DoesNotContain("<img src=x", html, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("&lt;script&gt;alert(&#39;x&#39;)&lt;/script&gt; &amp; &quot;soup&quot;", html, StringComparison.Ordinal);
        Assert.Equal(name, ShareKit.Meta(html, "og:title"));
    }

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

    [Fact]
    public async Task Page_HoldsNoOtherMemberData()
    {
        var other = _app.CreateClientFor("Other cook");
        await ShareKit.CreatePublishedAsync(other, ShareKit.Satay("Other recipe"));
        var html = await PageAsync();

        Assert.DoesNotContain("Other cook", html, StringComparison.Ordinal);
        Assert.DoesNotContain("Other recipe", html, StringComparison.Ordinal);
        Assert.DoesNotMatch(Email(), html);
    }

    private static string[] Hrefs(string html) => [.. Href().Matches(html).Select(match => match.Groups["href"].Value)];

    [GeneratedRegex("href=\"(?<href>[^\"]*)\"")]
    private static partial Regex Href();

    [GeneratedRegex(@"[\w.+-]+@[\w-]+\.\w+")]
    private static partial Regex Email();
}

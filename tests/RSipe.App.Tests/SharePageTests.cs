using System.Text.RegularExpressions;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The public page at /r/{code}: what it shows and who sees it. The labels and the language are in
// SharePageLabelsAndLanguageTests, and the tags, headers and unknown codes in SharePageHeadTests.
public sealed partial class SharePageTests : SharePageBase
{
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

    [Theory]
    [InlineData(RecipeSeasons.Summer, "<dt>Season</dt><dd>Summer</dd>")]
    [InlineData(RecipeSeasons.Winter | RecipeSeasons.Christmas, "<dt>Seasons</dt><dd>Winter, Christmas</dd>")]
    [InlineData(RecipeSeasons.None, null)]
    public async Task Page_ShowsTheSeasonsAsATile_AndNoneForNone(RecipeSeasons seasons, string? tile)
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Seasonal satay") with { Seasons = seasons });
        var link = await _author.MakeLinkAsync(recipe.Id);

        var html = await _app.Visitor().GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        if (tile is null)
        {
            Assert.DoesNotContain("<dt>Season", html, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains(tile, html, StringComparison.Ordinal);
        }
    }

    [Theory]
    [InlineData(RecipeStyle.Easy, RecipeSpice.Mild, "<dt>Style</dt><dd>Easy</dd>", "<dt>Spice</dt><dd>Mild</dd>")]
    [InlineData(RecipeStyle.Fancy, RecipeSpice.Hot, "<dt>Style</dt><dd>Fancy</dd>", "<dt>Spice</dt><dd>Hot</dd>")]
    [InlineData(RecipeStyle.None, RecipeSpice.None, null, null)]
    public async Task Page_ShowsTheStyleAndSpiceAsTiles_AndNoneForNone(RecipeStyle style, RecipeSpice spice, string? styleTile, string? spiceTile)
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author, ShareKit.Satay("Tagged satay") with { Style = style, Spice = spice });
        var link = await _author.MakeLinkAsync(recipe.Id);

        var html = await _app.Visitor().GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        if (styleTile is null)
        {
            Assert.DoesNotContain("<dt>Style", html, StringComparison.Ordinal);
            Assert.DoesNotContain("<dt>Spice", html, StringComparison.Ordinal);
        }
        else
        {
            Assert.Contains(styleTile, html, StringComparison.Ordinal);
            Assert.Contains(spiceTile!, html, StringComparison.Ordinal);
        }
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
        // Its links are the stylesheet, the icon, the source's own link and the license of the nutrition values: none to the app or an edit page.
        Assert.Equal(
            ["/app/icons/rsipe-logo-192.png", "/css/share.css", "https://creativecommons.org/licenses/by/4.0/deed.en", "https://example.com/satay"],
            Hrefs(html).Order(StringComparer.Ordinal).ToArray());
        Assert.DoesNotContain($"/recipes/{_recipe.Id}", html, StringComparison.Ordinal);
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

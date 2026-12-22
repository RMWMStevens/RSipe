using RSipe.App.Tests.Support;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The public page at /r/{code}: the diet and allergen row, and the language of the page and of the recipe's text.
public sealed class SharePageLabelsAndLanguageTests : SharePageBase
{
    [Fact]
    public async Task Page_ShowsTheDietAndAllergenRow_InEnglish()
    {
        var html = await PageAsync();

        // The satay holds chicken thigh (meat), and kecap manis (gluten, soybeans).
        Assert.Contains("<div class=\"label-row\" role=\"group\" aria-label=\"Diet and allergens\">", html, StringComparison.Ordinal);
        Assert.Matches("<li class=\"label-chip label-diet\"><svg [^>]*aria-hidden=\"true\"><path d=\"[^\"]+\"/></svg> Not vegetarian</li>", html);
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
        Assert.Contains(" Niet vegetarisch</li>", html, StringComparison.Ordinal);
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
}

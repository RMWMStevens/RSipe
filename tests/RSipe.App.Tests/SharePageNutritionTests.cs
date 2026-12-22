using RSipe.App.Tests.Support;
using RSipe.Lib.Globalization;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// The public page at /r/{code}: the nutrition of one portion, open, worked out by the same code as the app's block.
public sealed class SharePageNutritionTests : SharePageBase
{
    // What the app would show for the recipe: the shared page must say the same.
    private RecipeNutrition Expected() => RecipeNutrition.Of(_recipe.Ingredients, _recipe.YieldAmount, _recipe.YieldUnit);

    [Fact]
    public async Task Page_ShowsTheSameNumbersAsTheAppsBlock_InEnglish()
    {
        var expected = Expected();
        var culture = AppCultures.English();

        var html = await PageAsync();

        // The satay holds chicken thigh and onion, which count; ketjap manis and salt may not.
        Assert.True(expected.Counted >= 2);
        Assert.Contains($"<p id=\"nutrition-title\" class=\"nutrition-title\">Nutrition per person · about {NutritionText.Kcal(expected.Kcal, culture)} kcal</p>", html, StringComparison.Ordinal);
        Assert.Contains($"<dt>Protein</dt><dd>about {NutritionText.Grams(expected.Protein, culture)} g</dd>", html, StringComparison.Ordinal);
        Assert.Contains($"<dt>Carbohydrate</dt><dd>about {NutritionText.Grams(expected.Carbohydrate, culture)} g</dd>", html, StringComparison.Ordinal);
        Assert.Contains($"<dt>Fat</dt><dd>about {NutritionText.Grams(expected.Fat, culture)} g</dd>", html, StringComparison.Ordinal);
        Assert.Contains("Rough values from ingredient tables, not advice.", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_NamesTheIngredientsItDidNotCount_Once()
    {
        var expected = Expected();
        var names = string.Join(", ", expected.NotCounted.Select(ingredient => ingredient.NameEn));

        var html = await PageAsync();

        Assert.NotEmpty(expected.NotCounted);
        Assert.Contains($"<p class=\"note nutrition-not-counted\">Not counted: {names}</p>", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_CarriesTheSourceLineAndTheLicenseLink_InBothLanguages()
    {
        var english = await PageAsync();
        var dutch = await PageAsync("nl");

        Assert.Contains("Source: Dutch Food Composition Database, NEVO-online version 2025/9.0, National Institute for Public Health and the Environment (RIVM). License: <a href=\"https://creativecommons.org/licenses/by/4.0/deed.en\" target=\"_blank\" rel=\"noopener\">CC BY 4.0 <span class=\"visually-hidden\">(opens in a new tab)</span></a>. Adapted:", english, StringComparison.Ordinal);
        Assert.Contains("Bron: Nederlands Voedingsstoffenbestand, NEVO-online versie 2025/9.0, Rijksinstituut voor Volksgezondheid en Milieu (RIVM). Licentie: <a href=\"https://creativecommons.org/licenses/by/4.0/deed.nl\"", dutch, StringComparison.Ordinal);
        Assert.Contains("Voedingswaarde per persoon · ongeveer ", dutch, StringComparison.Ordinal);
    }

    // CC BY 4.0: the weights from Portie-online carry RIVM's own reference, the same words in both languages.
    [Theory]
    [InlineData(null)]
    [InlineData("nl")]
    public async Task Page_CreditsPortieOnlineForItsWeights(string? language)
    {
        var html = await PageAsync(language);

        Assert.Contains("Portie-online versie 2026/2.1, Rijksinstituut voor Volksgezondheid en Milieu (CC BY 4.0)", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_HidesTheNoteAndTheSourceBehindAnInfoDisclosure_InBothLanguages()
    {
        var english = await PageAsync();
        var dutch = await PageAsync("nl");

        // The values stay visible; only the note and the source are behind the (i), which needs no script.
        Assert.True(english.IndexOf("<dl class=\"nutrition-facts\">", StringComparison.Ordinal) < english.IndexOf("<details class=\"nutrition-info\">", StringComparison.Ordinal));
        Assert.Contains("<details class=\"nutrition-info\">\n<summary>", english, StringComparison.Ordinal);
        Assert.Contains("<span class=\"visually-hidden\">About these values</span></summary>", english, StringComparison.Ordinal);
        Assert.Contains("<span class=\"visually-hidden\">Over deze waarden</span></summary>", dutch, StringComparison.Ordinal);
        var details = english.IndexOf("<details class=\"nutrition-info\">", StringComparison.Ordinal);
        Assert.Contains("Rough values from ingredient tables, not advice.", english[details..], StringComparison.Ordinal);
        Assert.Contains("NEVO-online", english[details..], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_OfARecipeInPieces_SaysPerPiece()
    {
        var save = ShareKit.Satay("Satay skewers") with { YieldAmount = 12, YieldUnit = YieldUnit.Pieces };
        var recipe = await ShareKit.CreatePublishedAsync(_author, save);
        var link = await _author.MakeLinkAsync(recipe.Id);

        var html = await _app.Visitor().GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        Assert.Contains("Nutrition per piece · about ", html, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Page_WithNothingCountable_ShowsOnlyTheNotCountedLine()
    {
        var save = ShareKit.Satay("Dragon fruit") with
        {
            Ingredients = [new RecipeIngredientSave(2m, Unit.Gram, null, "dragon fruit powder", "en", null, null, false)],
            Steps = [new RecipeStep("Eat the dragon fruit powder.", null, false)],
        };
        var recipe = await ShareKit.CreatePublishedAsync(_author, save);
        var link = await _author.MakeLinkAsync(recipe.Id);

        var html = await _app.Visitor().GetStringAsync(new Uri(ShareKit.PathOf(link), UriKind.Relative), Token);

        Assert.Contains("<p class=\"note nutrition-none\">Not counted: dragon fruit powder</p>", html, StringComparison.Ordinal);
        Assert.DoesNotContain("class=\"nutrition\"", html, StringComparison.Ordinal);
        Assert.DoesNotContain("NEVO", html, StringComparison.Ordinal);
    }
}

using RSipe.App.Sharing;
using RSipe.App.Tests.Support;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// The shared page's look and words. Its stylesheet repeats the app's palette values, so the contrast
/// that <see cref="ThemeTests"/> calculates for the app holds on the shared page. Its words are the
/// app's words where the app has them, in both languages.
/// </summary>
public sealed class ShareStyleTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LightPalette_RepeatsTheAppsLightValues()
    {
        var share = CssPalette.Variables(await GetAsync("/css/share.css"), CssPalette.Root());
        var app = CssPalette.Variables(await GetAsync("/app/css/app.css"), CssPalette.AppLight());

        Assert.NotEmpty(share);
        Assert.All(share, pair => Assert.Equal(app[pair.Key], pair.Value));
    }

    [Fact]
    public async Task DarkPalette_RepeatsTheAppsDarkValues()
    {
        var share = CssPalette.Variables(await GetAsync("/css/share.css"), CssPalette.MediaDark());
        var app = CssPalette.Variables(await GetAsync("/app/css/app.css"), CssPalette.Root());

        Assert.NotEmpty(share);
        Assert.All(share, pair => Assert.Equal(app[pair.Key], pair.Value));
    }

    [Fact]
    public async Task Stylesheet_SetsTheSameVariablesInBothPalettes()
    {
        var css = await GetAsync("/css/share.css");

        Assert.Equal(
            CssPalette.Variables(css, CssPalette.Root()).Keys.Order(StringComparer.Ordinal),
            CssPalette.Variables(css, CssPalette.MediaDark()).Keys.Order(StringComparer.Ordinal));
    }

    // On screen the card, its tiles and the chips have no edge, and the chips use the app's soft pair.
    [Fact]
    public async Task ScreenRules_TilesAndChipsHaveNoEdge()
    {
        var rules = CssPalette.ScreenRules(await GetAsync("/css/share.css"));

        var tiles = rules.Where(rule => rule.Selector == ".tiles").ToList();
        Assert.NotEmpty(tiles);
        Assert.All(tiles, rule => Assert.Matches(@"border[^;]*transparent", rule.Body));

        var tile = rules.Where(rule => rule.Selector == ".tile").ToList();
        Assert.NotEmpty(tile);
        Assert.All(tile, rule => Assert.Contains("border: 0;", rule.Body));

        var chips = rules.Where(rule => rule.Selector == ".label-chip").ToList();
        Assert.NotEmpty(chips);
        Assert.All(chips, rule =>
        {
            Assert.Matches(@"border[^;]*transparent", rule.Body);
            Assert.Contains("color: var(--on-soft)", rule.Body);
            Assert.Contains("background: var(--soft)", rule.Body);
        });
    }

    // On screen the name "RSipe" is blue, as in the app's top bar; paper keeps the base rule's accent.
    [Fact]
    public async Task ScreenRules_NameIsBlue()
    {
        var rules = CssPalette.ScreenRules(await GetAsync("/css/share.css"));

        var brand = rules.Where(rule => rule.Selector == ".brand").ToList();
        Assert.NotEmpty(brand);
        Assert.All(brand, rule => Assert.Contains("color: var(--brand)", rule.Body));
    }

    [Fact]
    public void Words_HaveTheSameKeysInBothLanguages()
    {
        Assert.Equal(
            SharePageText.EnglishWords.Keys.Order(StringComparer.Ordinal),
            SharePageText.DutchWords.Keys.Order(StringComparer.Ordinal));
    }

    // A new type, yield unit or unit without a word would make the shared page of a recipe that uses it answer 500.
    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void Words_CoverEveryTypeYieldUnitAndUnit(bool dutch)
    {
        var text = dutch ? SharePageText.Dutch : SharePageText.English;

        Assert.NotEmpty(text.Types(RecipeTypeOrder.Defined));
        Assert.NotEmpty(text.Seasons(RecipeSeasonOrder.Defined));
        foreach (var unit in Enum.GetValues<YieldUnit>())
        {
            Assert.NotEmpty(text.Yield(1, unit));
            Assert.NotEmpty(text.Yield(4, unit));
        }

        foreach (var unit in Enum.GetValues<Unit>())
        {
            Assert.NotNull(text.Amount(1, unit));
            Assert.NotNull(text.Amount(2.5m, unit));
        }
    }

    [Theory]
    [InlineData("Strings.resx", false)]
    [InlineData("Strings.nl.resx", true)]
    public void Words_AreTheAppsWords_WhereTheAppHasThem(string file, bool dutch)
    {
        var app = ResourceTexts.Read(file);
        var words = dutch ? SharePageText.DutchWords : SharePageText.EnglishWords;

        var differing = words.Where(word => app.TryGetValue(word.Key, out var text) && text != word.Value)
            .Select(word => $"{word.Key}: page \"{word.Value}\", app \"{app[word.Key]}\"")
            .ToList();

        Assert.True(differing.Count == 0, string.Join(Environment.NewLine, differing));
        // The page-only keys are the ones the app lacks, and they all start with "Share".
        Assert.All(words.Keys.Where(key => !app.ContainsKey(key)), key => Assert.StartsWith("Share", key, StringComparison.Ordinal));
    }

    // The row's words are the app's (FoodStrings, without "Share" in front), and every allergen and diet has one. The nutrition block's
    // words are copies too.
    [Theory]
    [InlineData("FoodStrings.resx", false)]
    [InlineData("FoodStrings.nl.resx", true)]
    public void Words_AreTheAppsFoodWords_ForLabelsAndNutrition(string file, bool dutch)
    {
        var app = ResourceTexts.Read(file);
        var words = dutch ? SharePageText.DutchWords : SharePageText.EnglishWords;

        var keys = Enum.GetValues<Allergens>().Where(allergen => allergen != Allergens.None).Select(allergen => $"Allergen{allergen}")
            .Concat(Enum.GetValues<DietLevel>().Select(diet => $"LabelDiet{diet}"))
            .Concat(["LabelsTitle", "LabelsNoAllergens", "LabelsUnknown"])
            .Concat(["NutritionPerPeople", "NutritionPerPieces", "NutritionPerTins", "NutritionAbout", "NutritionProtein", "NutritionCarbohydrate", "NutritionFat",
                "NutritionNotCounted", "NutritionNote", "NutritionSource", "NutritionLicenseLink", "NutritionAdapted", "NutritionInfoLabel"]);
        foreach (var key in keys)
        {
            Assert.Equal(app[key], words[$"Share{key}"]);
        }
    }

    private async Task<string> GetAsync(string path) =>
        await factory.CreateClient().GetStringAsync(new Uri(path, UriKind.Relative), Token);
}

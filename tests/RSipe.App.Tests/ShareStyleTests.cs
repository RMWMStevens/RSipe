using System.Text.RegularExpressions;
using System.Xml.Linq;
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
public sealed partial class ShareStyleTests(AppFactory factory) : IClassFixture<AppFactory>
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task LightPalette_RepeatsTheAppsLightValues()
    {
        var share = Variables(await GetAsync("/css/share.css"), RootBlock());
        var app = Variables(await GetAsync("/app/css/app.css"), AppLight());

        Assert.NotEmpty(share);
        Assert.All(share, pair => Assert.Equal(app[pair.Key], pair.Value));
    }

    [Fact]
    public async Task DarkPalette_RepeatsTheAppsDarkValues()
    {
        var share = Variables(await GetAsync("/css/share.css"), ShareDark());
        var app = Variables(await GetAsync("/app/css/app.css"), RootBlock());

        Assert.NotEmpty(share);
        Assert.All(share, pair => Assert.Equal(app[pair.Key], pair.Value));
    }

    [Fact]
    public async Task Stylesheet_SetsTheSameVariablesInBothPalettes()
    {
        var css = await GetAsync("/css/share.css");

        Assert.Equal(
            Variables(css, RootBlock()).Keys.Order(StringComparer.Ordinal),
            Variables(css, ShareDark()).Keys.Order(StringComparer.Ordinal));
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
        var app = XDocument.Load(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Resources", file)).Root!.Elements("data")
            .ToDictionary(data => (string)data.Attribute("name")!, data => (string)data.Element("value")!, StringComparer.Ordinal);
        var words = dutch ? SharePageText.DutchWords : SharePageText.EnglishWords;

        var differing = words.Where(word => app.TryGetValue(word.Key, out var text) && text != word.Value)
            .Select(word => $"{word.Key}: page \"{word.Value}\", app \"{app[word.Key]}\"")
            .ToList();

        Assert.True(differing.Count == 0, string.Join(Environment.NewLine, differing));
        // The page-only keys are the ones the app lacks, and they all start with "Share".
        Assert.All(words.Keys.Where(key => !app.ContainsKey(key)), key => Assert.StartsWith("Share", key, StringComparison.Ordinal));
    }

    // The row's words are the app's (FoodStrings, without "Share" in front), and every allergen and diet has one.
    [Theory]
    [InlineData("FoodStrings.resx", false)]
    [InlineData("FoodStrings.nl.resx", true)]
    public void LabelWords_AreTheAppsFoodWords_ForEveryDietAndAllergen(string file, bool dutch)
    {
        var app = XDocument.Load(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Resources", file)).Root!.Elements("data")
            .ToDictionary(data => (string)data.Attribute("name")!, data => (string)data.Element("value")!, StringComparer.Ordinal);
        var words = dutch ? SharePageText.DutchWords : SharePageText.EnglishWords;

        var keys = Enum.GetValues<Allergens>().Where(allergen => allergen != Allergens.None).Select(allergen => $"Allergen{allergen}")
            .Concat(Enum.GetValues<DietLevel>().Select(diet => $"LabelDiet{diet}"))
            .Concat(["LabelsTitle", "LabelsNoAllergens", "LabelsUnknown"]);
        foreach (var key in keys)
        {
            Assert.Equal(app[key], words[$"Share{key}"]);
        }
    }

    private async Task<string> GetAsync(string path) =>
        await factory.CreateClient().GetStringAsync(new Uri(path, UriKind.Relative), Token);

    private static Dictionary<string, string> Variables(string css, Regex blockPattern)
    {
        var block = blockPattern.Match(Comment().Replace(css, ""));
        Assert.True(block.Success, "The stylesheet has no such palette block");
        return Variable().Matches(block.Groups["body"].Value)
            .ToDictionary(match => match.Groups["name"].Value, match => match.Groups["value"].Value.Trim());
    }

    [GeneratedRegex(@"/\*.*?\*/", RegexOptions.Singleline)]
    private static partial Regex Comment();

    [GeneratedRegex(@"--(?<name>[\w-]+):\s*(?<value>[^;]+);")]
    private static partial Regex Variable();

    // The first :root block: the light palette in share.css, the dark palette in app.css (its light one is in :root[data-theme="light"]).
    [GeneratedRegex(@"(?m)^:root\s*\{(?<body>[^}]*)\}")]
    private static partial Regex RootBlock();

    [GeneratedRegex(@"prefers-color-scheme: dark\)\s*\{\s*:root\s*\{(?<body>[^}]*)\}")]
    private static partial Regex ShareDark();

    [GeneratedRegex(@"(?m)^:root\[data-theme=""light""\]\s*\{(?<body>[^}]*)\}")]
    private static partial Regex AppLight();
}

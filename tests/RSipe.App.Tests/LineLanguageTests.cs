using System.Globalization;
using System.Text.RegularExpressions;
using RSipe.App.Sharing;
using RSipe.App.Tests.Support;
using RSipe.Client.Components;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// After "Show original" the names, units and numbers of a recipe follow the language of its text
/// (<see cref="LineLanguages"/>). The unit words stand in three places, and the pages hand the language on to their lines.
/// </summary>
public sealed partial class LineLanguageTests
{
    [Theory]
    [InlineData(RecipeLanguages.English, "Strings.resx")]
    [InlineData(RecipeLanguages.Dutch, "Strings.nl.resx")]
    public void UnitWordsOfALine_AreThoseOfTheAppAndTheSharedPage(string language, string file)
    {
        var words = ResourceTexts.Read(file);
        var shared = language == RecipeLanguages.Dutch ? SharePageText.Dutch : SharePageText.English;
        var culture = new CultureInfo(language == RecipeLanguages.Dutch ? "nl-NL" : "en-GB");

        foreach (var unit in Enum.GetValues<Unit>())
        {
            foreach (var amount in new[] { 1m, 1.5m, 2m })
            {
                var written = RecipeWords.Amount(language, amount, unit);
                Assert.Equal(RecipeWords.Amount(key => words[key], culture, amount, unit), written);
                Assert.Equal(shared.Amount(amount, unit), written);
            }
        }
    }

    [Theory]
    [InlineData("en", "nl", "2 el")]
    [InlineData("nl", "en", "2 tbsp")]
    public void AmountOfALineInTheOtherLanguage_HasItsUnitWord(string app, string line, string expected)
    {
        var before = CultureInfo.CurrentUICulture;
        CultureInfo.CurrentUICulture = new CultureInfo(app);
        try
        {
            Assert.Equal(expected, RecipeText.Amount(new EnglishWords(), 2m, Unit.Tablespoon, line));
        }
        finally
        {
            CultureInfo.CurrentUICulture = before;
        }
    }

    // Each list and step on the recipe page and in cooking mode gets the languages.
    [Theory]
    [InlineData("Pages/RecipePage.razor", "<RecipeIngredientList ")]
    [InlineData("Pages/RecipePage.razor", "<StepList ")]
    [InlineData("Pages/CookingPage.razor", "<CookingIngredients ")]
    [InlineData("Pages/CookingPage.razor", "<CookingStepBody ")]
    public void EveryListAndStep_GetsTheLanguagesOfTheLines(string file, string tag)
    {
        var uses = Source(file).Split(tag)[1..];

        Assert.NotEmpty(uses);
        Assert.All(uses, use => Assert.Contains("Languages=\"Languages\"", use.Split("/>")[0], StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Pages/RecipePage.State.cs", "LineLanguages.For(_source, _recipe, _variation, RecipeText.Language)")]
    [InlineData("Pages/CookingPage.razor", "LineLanguages.For(_source, _recipe, _variation, RecipeText.Language)")]
    [InlineData("Pages/RecipePage.Variations.cs", "Languages.Recipe, RecipeText.Language")]
    [InlineData("Pages/CookingPage.Loading.cs", "Languages.Recipe, RecipeText.Language")]
    [InlineData("Pages/CookingPage.Loading.cs", "textLanguage, RecipeText.Language")]
    [InlineData("Components/RecipeIngredientList.razor", "Note=\"@line.Note\" Language=\"@language\"")]
    [InlineData("Components/RecipeIngredientList.razor", "<LineMark Line=\"Applied.Lines[group.Start + index]\" Language=\"@language\"")]
    [InlineData("Components/CookingIngredients.razor", "Languages.Of(Applied.Lines[")]
    [InlineData("Components/StepList.razor", "Language=\"@Languages.Of(applied)\"")]
    [InlineData("Components/CookingStepBody.razor", "Language=\"@Languages.Of(Steps.Applied[Step - 1])\"")]
    [InlineData("Components/StepText.razor", "RecipeText.Amount(Text, ")]
    [InlineData("Components/StepText.razor", "lang=\"@AmountLang\"")]
    [InlineData("Components/IngredientLineText.razor", "lang=\"@Lang\"")]
    [InlineData("Components/LineMark.razor", "Language=\"@Language\"")]
    [InlineData("Components/VariationPicker.razor", "LineLanguages.For(Source, Recipe, Selected, RecipeText.Language).Variation")]
    [InlineData("Components/VariationPicker.razor", "Second=\"@second\" Lang=\"@lang\"")]
    public void TheLanguageOfALine_ReachesWhatWritesIt(string file, string expected) =>
        Assert.Contains(expected, Source(file), StringComparison.Ordinal);

    // An older version (History) is never translated: every line of it is in its own language.
    [Fact]
    public void AnOlderVersion_WritesEveryLineInItsLanguage()
    {
        var version = Source("Components/RecipeVersion.razor");

        var lines = IngredientLine().Matches(version);
        Assert.NotEmpty(lines);
        Assert.All(lines, line => Assert.Contains("Language=\"@Language\"", line.Value, StringComparison.Ordinal));
    }

    // Warnings, "Not counted" and offers are the app's own lines: they stay in the app's language.
    [Theory]
    [InlineData("Components/FoodRuleBlock.razor")]
    [InlineData("Components/NutritionBlock.razor")]
    [InlineData("Components/SwapTip.razor")]
    public void TheAppsOwnLines_DoNotFollowTheLinesOfTheRecipe(string file) =>
        Assert.DoesNotContain("Languages", Source(file), StringComparison.Ordinal);

    [Theory]
    [InlineData("Strings.resx")]
    [InlineData("Strings.nl.resx")]
    public void VariationSwapped_HoldsEachNameOnce(string file)
    {
        var text = ResourceTexts.Read(file)["VariationSwapped"];

        Assert.Equal(1, text.Split("{0}").Length - 1);
        Assert.Equal(1, text.Split("{1}").Length - 1);
    }

    [GeneratedRegex("<IngredientLineText [^>]*/>")]
    private static partial Regex IngredientLine();

    private static string Source(string file) => File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", file));
}

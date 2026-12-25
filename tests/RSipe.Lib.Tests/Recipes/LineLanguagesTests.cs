using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.Lib.Tests.Recipes;

/// <summary>Which language the names, units and numbers of a recipe on screen are in.</summary>
public sealed class LineLanguagesTests
{
    private static readonly IngredientName Chicken = new(1, "kip", null, "chicken", null);
    private static readonly IngredientName Onion = new(2, "ui", "uien", "onion", "onions");
    private static readonly IngredientName Leek = new(3, "prei", "preien", "leek", "leeks");
    private static readonly IngredientName Butter = new(4, "roomboter", null, "butter", null, DietLevel.Vegetarian, Allergens.Milk, ShortNames: "boter");
    private static readonly IngredientName PlantButter = new(5, "margarine", null, "margarine", null, DietLevel.Vegan, Allergens.None);

    private static RecipeIngredientLine Line(IngredientName ingredient, decimal amount = 1, Unit unit = Unit.Piece) =>
        new(amount, unit, ingredient, null, null, false);

    private static RecipeVariation LeekVariation() =>
        new("Met prei", [new(VariationChangeKind.Replace, 1, Line(Leek, 2)), new(VariationChangeKind.Add, null, Line(Butter, 2, Unit.Tablespoon))], [new("Snijd de prei.", null, false, null, 1)]);

    private static RecipeDetails Recipe(string? language, string? variationLanguage) => new(
        1, "Kippensoep", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList, SourceKind.Own, null, null, null, false, true, "Ann", 3,
        [Line(Chicken), Line(Onion)],
        [new RecipeStep("Snijd de ui.", null, false)],
        [],
        [new ContributedVariation(9, "Bas", false, false, false, LeekVariation(), [], variationLanguage)],
        Language: language);

    private static readonly int Contributed = ContributedVariation.NumberOf(9);

    // The recipe's language, the variation's, the app's, and whether the original is on screen.
    [Theory]
    [InlineData("nl", null, "en", true, "nl", "nl")]
    [InlineData("nl", "en", "en", true, "nl", "en")]
    [InlineData("nl", "nl", "en", true, "nl", "nl")]
    [InlineData("en", "nl", "nl", true, "en", "nl")]
    [InlineData("en", null, "nl", true, "en", "en")]
    [InlineData("nl", "nl", "en", false, "en", "en")]
    [InlineData("en", "en", "nl", false, "nl", "nl")]
    [InlineData(null, "nl", "en", true, "en", "nl")]
    [InlineData(null, "en", "nl", true, "nl", "en")]
    [InlineData(null, null, "en", true, "en", "en")]
    [InlineData(null, null, "nl", true, "nl", "nl")]
    public void For_EachRecipeVariationAndAppLanguage_GivesTheLanguagesOfTheTextOnScreen(string? recipe, string? variation, string app, bool original, string expected, string expectedVariation)
    {
        var source = Recipe(recipe, variation);
        var shown = original ? source : source with { Name = "Translated" };

        Assert.Equal(new LineLanguages(expected, expectedVariation), LineLanguages.For(source, shown, Contributed, app));
    }

    [Fact]
    public void For_AnAuthorsVariation_IsInTheRecipesLanguage()
    {
        var source = Recipe("nl", "en") with { Variations = [LeekVariation()] };

        Assert.Equal(new LineLanguages("nl", "nl"), LineLanguages.For(source, source, 1, "en"));
    }

    // The bug report: a Dutch recipe read in an English app, after "Show original", with a variation that has leek.
    [Theory]
    [InlineData("nl", "en", "2 preien", "2 el roomboter", "1 kip")]
    [InlineData("en", "nl", "2 leeks", "2 tbsp butter", "1 chicken")]
    public void Lines_OfAnOriginalRecipeInTheOtherLanguage_AreInItsLanguage(string recipe, string app, string leek, string butter, string chicken)
    {
        var source = Recipe(recipe, recipe);
        var languages = LineLanguages.For(source, source, Contributed, app);
        var applied = RecipeVariations.Apply(source, Contributed, languages.Recipe);

        var written = applied.Lines.Select(line =>
        {
            var language = languages.Of(line);
            var (amount, unit) = (line.Line.Amount, line.Line.Unit);
            return $"{RecipeWords.Amount(language, amount, unit)} {IngredientText.Name(line.Line.Ingredient, amount, unit, language)}";
        });

        Assert.Equal([chicken, leek, butter], written);
    }

    [Fact]
    public void Of_AReplacedOrAddedLineAndAnOwnStep_TakeTheVariationsLanguage_AndASwappedLineTheRecipes()
    {
        var languages = new LineLanguages("nl", "en");

        Assert.Equal("nl", languages.Of(new AppliedLine(Line(Chicken), AppliedLineKind.Base, null)));
        Assert.Equal("en", languages.Of(new AppliedLine(Line(Leek), AppliedLineKind.Replaced, Onion)));
        Assert.Equal("en", languages.Of(new AppliedLine(Line(Leek), AppliedLineKind.Added, null)));
        Assert.Equal("nl", languages.Of(new AppliedLine(Line(PlantButter), AppliedLineKind.Added, null, new LineSwap(Line(Butter), null))));
        Assert.Equal("en", languages.Of(new AppliedStep(new RecipeStep("Cut.", null, false), OwnStep: true, [])));
        Assert.Equal("nl", languages.Of(new AppliedStep(new RecipeStep("Cut.", null, false), OwnStep: false, [])));
    }

    [Fact]
    public void For_ATranslatedCopyWithAVariationNamedTheSameInBothLanguages_TakesTheAppLanguage()
    {
        var source = Recipe("nl", "nl");
        var vegan = source.ContributedVariations[0] with { Variation = LeekVariation() with { Name = "Vegan" } };
        source = source with { ContributedVariations = [vegan] };
        var translated = source with { Name = "Chicken soup" };

        Assert.Equal(new LineLanguages("en", "en"), LineLanguages.For(source, translated, Contributed, "en"));
    }

    [Theory]
    [InlineData("nl", 1.5, Unit.Kilogram, "1,5 kg")]
    [InlineData("en", 1.5, Unit.Kilogram, "1.5 kg")]
    [InlineData("nl", 2, Unit.Tablespoon, "2 el")]
    [InlineData("en", 2, Unit.Tablespoon, "2 tbsp")]
    [InlineData("nl", 1, Unit.Teaspoon, "1 tl")]
    [InlineData("en", 1, Unit.Teaspoon, "1 tsp")]
    [InlineData("nl", 1, Unit.Pinch, "1 snufje")]
    [InlineData("nl", 2, Unit.Pinch, "2 snufjes")]
    [InlineData("en", 1, Unit.Pinch, "1 pinch")]
    [InlineData("en", 2, Unit.Pinch, "2 pinches")]
    [InlineData("nl", 200, Unit.Gram, "200 g")]
    [InlineData("en", 250, Unit.Millilitre, "250 ml")]
    [InlineData("en", 1, Unit.Litre, "1 l")]
    public void Amount_InEachLanguage_HasItsUnitWordAndNumberFormat(string language, double amount, Unit unit, string expected)
    {
        Assert.Equal(expected, RecipeWords.Amount(language, (decimal)amount, unit));
    }

    // A Dutch step in an English app: the word a variation puts in for a short word is Dutch.
    [Fact]
    public void Variation_ReplacingAShortWordOfADutchStep_TakesTheDutchName()
    {
        var source = Recipe("nl", "nl") with
        {
            Ingredients = [Line(Butter)],
            Steps = [new RecipeStep("Smelt de boter.", null, false)],
            Variations = [new RecipeVariation("Vegan", [new(VariationChangeKind.Replace, 0, Line(PlantButter))], [])],
        };

        var applied = RecipeVariations.Apply(source, 1, LineLanguages.For(source, source, 1, "en").Recipe);

        Assert.Equal("Smelt de margarine.", applied.Steps.Single().Step.Text);
    }

    // The same for a catalogue swap, whose tip stays in the app's language.
    [Fact]
    public void Swap_ReplacingAShortWordOfADutchStep_TakesTheDutchName_AndKeepsTheTipInTheAppsLanguage()
    {
        var aquafaba = new IngredientName(6, "aquafaba", null, "chickpea water", null, DietLevel.Vegan, Allergens.None);
        var egg = new IngredientName(7, "kippenei", null, "egg", null, DietLevel.Vegetarian, Allergens.Eggs, ShortNames: "ei");
        CatalogueSwap[] swaps = [new(1, egg, aquafaba, 45, Unit.Millilitre, "Klop het eerst los.", "Whisk it first.")];
        var source = Recipe("nl", "nl") with { Ingredients = [Line(egg)], Steps = [new RecipeStep("Voeg het ei toe.", null, false)] };

        var applied = RecipeSwaps.Apply(source, RecipeVariations.Original, new FoodRules(DietLevel.Vegan, Allergens.None, [], []), swaps, "nl", "en");

        Assert.Equal("Voeg het aquafaba toe.", applied.Steps.Single().Step.Text);
        Assert.Equal("Whisk it first.", Assert.Single(applied.SwapsMade).Tip);
    }
}

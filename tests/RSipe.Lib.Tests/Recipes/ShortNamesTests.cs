using System.Text.Json;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

/// <summary>A short word of a catalogue ingredient ("boter" for roomboter) counts as naming it, wherever a step is read.</summary>
public sealed class ShortNamesTests
{
    private static readonly IngredientName ButterName = new(1, "roomboter", null, "butter", null, ShortNames: "boter");
    private static readonly IngredientName GratedCheeseName = new(2, "geraspte kaas", null, "grated cheese", null, ShortNames: "kaas;cheese");
    private static readonly IngredientName ParmesanName = new(3, "parmezaanse kaas", null, "parmesan", null, ShortNames: "parmezaan;kaas;cheese");
    private static readonly IngredientName PeanutButterName = new(4, "pindakaas", null, "peanut butter", null);
    private static readonly IngredientName OnionName = new(5, "ui", "uien", "onion", "onions", ShortNames: "uitje");
    private static readonly IngredientName RedOnionName = new(6, "rode ui", "rode uien", "red onion", "red onions", ShortNames: "ui;uien;onion;onions");
    private static readonly IngredientName ChickenBreastName = new(7, "kipfilet", null, "chicken breast", null, ShortNames: "kip;chicken");

    private static CoverageIngredient Of(IngredientName name) => CoverageIngredient.Of(name);

    private static IReadOnlyList<string> Missing(IngredientName[] ingredients, params string[] steps) =>
        IngredientCoverage.Missing(ingredients.Select(Of), steps);

    [Fact]
    public void Missing_AShortWord_CoversTheIngredient()
    {
        Assert.Empty(Missing([ButterName], "Smelt de boter in de pan."));
    }

    [Fact]
    public void Missing_TheShortWordOfAnotherIngredient_DoesNotCoverIt()
    {
        Assert.Equal([Of(ButterName).Key], Missing([ButterName, GratedCheeseName], "Strooi de kaas erover."));
    }

    [Fact]
    public void Missing_KaasForGeraspteKaas_IsCovered_ButNotForPindakaas()
    {
        Assert.Empty(Missing([GratedCheeseName], "Strooi de kaas erover."));
        Assert.Equal([Of(PeanutButterName).Key], Missing([PeanutButterName], "Strooi de kaas erover."));
    }

    [Fact]
    public void Missing_AShortWordInsideAnotherWord_DoesNotCount()
    {
        // "boter" stands in "boterham", but not as a whole word.
        Assert.Equal([Of(ButterName).Key], Missing([ButterName], "Beleg de boterham."));
    }

    [Fact]
    public void Missing_AShortWordTwoIngredientsShare_CoversBoth()
    {
        Assert.Empty(Missing([GratedCheeseName, ParmesanName], "Strooi de kaas erover."));
    }

    [Fact]
    public void Missing_AFullNameBeatsAShortWord_SoOnlyTheIngredientWithThatNameIsCovered()
    {
        var missing = Missing([OnionName, RedOnionName], "Bak de ui.");

        Assert.Equal([Of(RedOnionName).Key], missing);
    }

    [Fact]
    public void Missing_AShortWordWithoutTheFullNameInTheRecipe_CoversTheIngredient()
    {
        Assert.Empty(Missing([RedOnionName], "Bak de ui."));
    }

    [Fact]
    public void Missing_ALongerNameStillBeatsAShortWord()
    {
        // "rode ui" is one mention of red onion; "ui" in it is not a second one.
        Assert.Equal([Of(OnionName).Key], Missing([OnionName, RedOnionName], "Bak de rode ui."));
    }

    [Fact]
    public void Missing_ShortWordsOfBothLanguages_Count()
    {
        Assert.Empty(Missing([ChickenBreastName], "Cook the chicken."));
        Assert.Empty(Missing([ChickenBreastName], "Bak de kip."));
    }

    [Fact]
    public void Of_ReadsTheStoredText_AndIgnoresEmptyWords()
    {
        var ingredient = Of(new IngredientName(9, "a", null, "b", null, ShortNames: " x ;;y"));

        Assert.Equal(["x", "y"], ingredient.ShortNames);
        Assert.Empty(Of(ButterName with { ShortNames = null }).ShortNames!);
    }

    [Fact]
    public void Json_HoldsShortNamesOnly_NotTheSplitWords()
    {
        var json = JsonSerializer.Serialize(ButterName, RSipeJsonContext.Default.IngredientName);

        Assert.Contains("\"shortNames\":\"boter\"", json);
        Assert.DoesNotContain("shortWords", json);
    }

    [Fact]
    public void WithNamesOf_Replacement_KeepsTheShortWordsOfBothLines()
    {
        var replacement = Of(ButterName).WithNamesOf(Of(GratedCheeseName));

        Assert.Equal(["boter", "kaas", "cheese"], replacement.ShortNames);
        Assert.Equal(Of(ButterName).Key, replacement.Key);
    }

    [Fact]
    public void Of_AShortWord_GetsTheAmount()
    {
        var line = new RecipeIngredientLine(50, Unit.Gram, ButterName, null, null, false);

        var amounts = StepAmounts.Of(["Smelt de boter."], [line]);

        Assert.Equal(["Smelt de boter", "."], amounts[1].Select(piece => piece.Text));
        Assert.Equal([line], amounts[1][0].Lines);
    }

    [Fact]
    public void StrikesIn_AShortWordOfAnAvoidedIngredient_IsStruck()
    {
        var avoided = new FoodRules(null, Allergens.None, [ButterName], []);
        var line = new RecipeIngredientLine(50, Unit.Gram, ButterName, null, null, false);
        var report = FoodRuleReport.Of(avoided, [new AppliedLine(line, AppliedLineKind.Base, null)]);

        var strikes = report.StrikesIn("Smelt de boter.");

        var strike = Assert.Single(strikes);
        Assert.Equal(ButterName, strike.Ingredient);
    }
}

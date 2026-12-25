using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using static RSipe.Lib.Tests.Food.FoodKit;

namespace RSipe.Lib.Tests.Food;

public sealed class SpiceWarningTests
{
    private static readonly IngredientName Chilli = new(20, "rode peper", null, "red chilli", null, DietLevel.Vegan, Allergens.None);
    private static readonly IngredientName Sambal = new(21, "sambal oelek", null, "sambal oelek", null, DietLevel.Vegan, Allergens.None);

    private static readonly AppliedLine[] HotLines = [Applied(Rice), Applied(Chilli), Applied(Sambal), Applied(Chilli)];

    private static CheckedFoodRules Checked(RecipeSpice mine = RecipeSpice.None, GroupFoodRulePart? group = null) =>
        new(Rules() with { SpiceMax = mine }, group);

    private static GroupFoodRulePart Group(RecipeSpice extra, params (string Name, RecipeSpice Max)[] people)
    {
        var rules = people.Select((person, at) => new GroupPersonRules(at + 2, person.Name, null, Allergens.None, [], person.Max)).ToArray();
        return new GroupFoodRulePart(1, "Home", null, Allergens.None, [])
        {
            SpiceMax = rules.Aggregate(extra, (lowest, person) => FoodRuleMerge.Lowest(lowest, person.SpiceMax)),
            Extra = Rules() with { SpiceMax = extra },
            People = rules,
        };
    }

    [Theory]
    [InlineData(RecipeSpice.None, RecipeSpice.None, RecipeSpice.None)]
    [InlineData(RecipeSpice.None, RecipeSpice.Mild, RecipeSpice.Mild)]
    [InlineData(RecipeSpice.Mild, RecipeSpice.None, RecipeSpice.Mild)]
    [InlineData(RecipeSpice.Medium, RecipeSpice.NotSpicy, RecipeSpice.NotSpicy)]
    [InlineData(RecipeSpice.NotSpicy, RecipeSpice.Medium, RecipeSpice.NotSpicy)]
    public void Lowest_TakesTheStricterLimit_AndNoneIsNoLimit(RecipeSpice first, RecipeSpice second, RecipeSpice lowest) =>
        Assert.Equal(lowest, FoodRuleMerge.Lowest(first, second));

    [Fact]
    public void Merge_HasTheLowestLimitOfTheReaderAndTheGroup()
    {
        var merged = Checked(RecipeSpice.Medium, Group(RecipeSpice.None, ("Anna", RecipeSpice.NotSpicy))).Merged;

        Assert.Equal(RecipeSpice.NotSpicy, merged.SpiceMax);
        Assert.False(merged.HasAvoidRules);
    }

    [Fact]
    public void Of_ALevelAboveTheLimit_NamesEveryoneAboveTheirs_AndTheHotIngredientsOnce()
    {
        var rules = Checked(RecipeSpice.Mild, Group(RecipeSpice.Medium, ("Anna", RecipeSpice.NotSpicy), ("Bas", RecipeSpice.None)));

        var warning = SpiceWarning.Of(rules, RecipeSpice.Hot, null, [Rice, Chilli, Sambal, Chilli])!;

        Assert.Equal(RecipeSpice.Hot, warning.Level);
        Assert.Equal(
            [new SpiceOver(null, false, RecipeSpice.Mild), new SpiceOver("Anna", false, RecipeSpice.NotSpicy), new SpiceOver("Home", true, RecipeSpice.Medium)],
            warning.Over);
        Assert.Equal([Chilli, Sambal], warning.Hot);
        Assert.False(warning.CheckVariation);
    }

    [Fact]
    public void Of_ALevelAboveTheLimitOfOneOtherPerson_LeavesTheReaderOut()
    {
        var rules = Checked(RecipeSpice.Medium, Group(RecipeSpice.None, ("Anna", RecipeSpice.NotSpicy)));

        var warning = SpiceWarning.Of(rules, RecipeSpice.Medium, null, [Rice])!;

        Assert.Equal([new SpiceOver("Anna", false, RecipeSpice.NotSpicy)], warning.Over);
        Assert.Empty(warning.Hot);
    }

    [Theory]
    [InlineData(RecipeSpice.Mild, RecipeSpice.Mild)]
    [InlineData(RecipeSpice.NotSpicy, RecipeSpice.Mild)]
    [InlineData(RecipeSpice.None, RecipeSpice.Mild)]
    [InlineData(RecipeSpice.Hot, RecipeSpice.None)]
    public void Of_WithinTheLimit_OrWithoutALevelOrALimit_SaysNothing(RecipeSpice level, RecipeSpice max) =>
        Assert.Null(SpiceWarning.Of(Checked(max), level, null, [Chilli]));

    [Fact]
    public void Of_ASpicyVariationWithinTheLimit_AsksToCheckIt()
    {
        var warning = SpiceWarning.Of(Checked(RecipeSpice.Mild), RecipeSpice.Mild, VariationCode.Spicy, [Chilli])!;

        Assert.True(warning.CheckVariation);
        Assert.Empty(warning.Over);
        Assert.Empty(warning.Hot);
    }

    [Theory]
    [InlineData(RecipeSpice.Mild, VariationCode.Vegan)]
    [InlineData(RecipeSpice.None, VariationCode.Spicy)]
    public void Of_AnotherVariation_OrARecipeWithoutALevel_SaysNothing(RecipeSpice level, VariationCode code) =>
        Assert.Null(SpiceWarning.Of(Checked(RecipeSpice.Mild), level, code, [Chilli]));

    [Fact]
    public void Of_AMilderVariationOfAHotRecipe_KeepsTheWarning_WithoutAHotIngredientLine()
    {
        var warning = SpiceWarning.Of(Checked(RecipeSpice.Mild), RecipeSpice.Hot, VariationCode.Vegan, [Rice])!;

        Assert.Single(warning.Over);
        Assert.Empty(warning.Hot);
    }

    [Fact]
    public void Of_ASpicyVariationOfARecipeAlreadyTooSpicy_OnlyWarns()
    {
        var warning = SpiceWarning.Of(Checked(RecipeSpice.Mild), RecipeSpice.Hot, VariationCode.Spicy, [Chilli])!;

        Assert.NotEmpty(warning.Over);
        Assert.False(warning.CheckVariation);
    }

    [Fact]
    public void Report_WithOnlyASpiceWarning_HasNoLineToShow_AndCountsNoAvoidedLine()
    {
        var report = FoodRuleReport.Of(Checked(RecipeSpice.Mild), HotLines, RecipeSpice.Hot);

        Assert.True(report.IsEmpty);
        Assert.NotEmpty(report.Spice!.Over);
        Assert.False(report.HasAvoid);
        Assert.Equal(0, report.AvoidCount);
        Assert.Empty(report.StrikesIn("Add the red chilli."));
        Assert.Equal([Chilli, Sambal], report.Spice!.Hot);
    }

    [Fact]
    public void Report_WithoutALevel_IsEmpty()
    {
        var report = FoodRuleReport.Of(Checked(RecipeSpice.NotSpicy), HotLines);

        Assert.Same(FoodRuleReport.None, FoodRuleReport.Of(Checked(), HotLines, RecipeSpice.Hot));
        Assert.True(report.IsEmpty);
        Assert.Null(report.Spice);
    }
}

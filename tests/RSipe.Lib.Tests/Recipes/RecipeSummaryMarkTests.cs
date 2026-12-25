using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeSummaryMarkTests
{
    [Theory]
    [InlineData(false, false, false, RecipeFilterFit.None, false, RecipeFilterFit.None)]
    [InlineData(true, false, false, RecipeFilterFit.None, true, RecipeFilterFit.None)]
    [InlineData(true, true, false, RecipeFilterFit.None, false, RecipeFilterFit.Swaps)]
    [InlineData(true, false, true, RecipeFilterFit.Swaps, false, RecipeFilterFit.Variation)]
    [InlineData(true, true, false, RecipeFilterFit.Variation, false, RecipeFilterFit.Variation)]
    [InlineData(false, false, false, RecipeFilterFit.Variation, false, RecipeFilterFit.Variation)]
    [InlineData(true, false, false, RecipeFilterFit.Swaps, true, RecipeFilterFit.Swaps)]
    public void Card_ShowsTheWarningOfTheRules_AndOneFitMarkForRulesAndFilters(
        bool breaks, bool swaps, bool variation, RecipeFilterFit filter, bool warns, RecipeFilterFit mark)
    {
        var recipe = new RecipeSummary(1, "Soup", RecipeTypes.Dinner, null, null, false, false, breaks,
            FitsWithSwaps: swaps, FitsWithVariation: variation, FilterFit: filter);

        Assert.Equal(warns, recipe.WarnsOfRules);
        Assert.Equal(mark, recipe.FitMark);
    }
}

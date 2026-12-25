using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class SpiceSuggestionTests
{
    private static IngredientName Ingredient(int id, string nameEn) => new(id, null, null, nameEn, null);

    [Fact]
    public void Of_NoIngredients_GivesNoHotOnes()
    {
        Assert.Empty(SpiceSuggestion.Of([]));
        Assert.Empty(SpiceSuggestion.Of([null]));
    }

    [Fact]
    public void Of_AnIngredientWithoutAnEnglishName_GivesNoHotOnes()
    {
        Assert.Empty(SpiceSuggestion.Of([new IngredientName(1, "rode peper", null, null, null)]));
    }

    [Fact]
    public void Of_HotIngredients_GivesThemEachOnceInOrder()
    {
        var hot = SpiceSuggestion.Of(
        [
            Ingredient(1, "red chilli"),
            Ingredient(2, "rice"),
            Ingredient(3, "sambal oelek"),
            Ingredient(1, "red chilli"),
        ]);

        Assert.Equal([1, 3], hot.Select(ingredient => ingredient.Id).ToArray());
    }

    [Fact]
    public void Of_TheNameWithAnotherCaseOrAccent_StillCounts()
    {
        var hot = SpiceSuggestion.Of([Ingredient(1, "Jalapeño Pepper")]);

        Assert.Single(hot);
    }

    [Fact]
    public void Names_AreTheTwelveHotNames()
    {
        Assert.Equal(12, SpiceSuggestion.Names.Count());
        Assert.Contains("red curry paste", SpiceSuggestion.Names);
        Assert.Contains("yellow curry paste", SpiceSuggestion.Names);
    }
}

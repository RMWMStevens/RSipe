using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeLabelsTests
{
    private static IngredientName Of(DietLevel? diet, Allergens? allergens = Allergens.None, int id = 1, string name = "x") =>
        new(id, name, null, name, null, diet, allergens);

    [Fact]
    public void Of_AllVegan_IsVegan_WithNoAllergens()
    {
        var labels = RecipeLabels.Of([Of(DietLevel.Vegan, id: 1), Of(DietLevel.Vegan, id: 2)]);

        Assert.Equal(DietLevel.Vegan, labels.Diet);
        Assert.Equal(Allergens.None, labels.Allergens);
        Assert.Empty(labels.Unknown);
        Assert.False(labels.IsEmpty);
    }

    [Theory]
    [InlineData(DietLevel.Vegetarian)]
    [InlineData(DietLevel.Fish)]
    [InlineData(DietLevel.Meat)]
    public void Of_TheLeastStrictLineGivesTheDiet(DietLevel least) =>
        Assert.Equal(least, RecipeLabels.Of([Of(DietLevel.Vegan, id: 1), Of(least, id: 2), Of(DietLevel.Vegan, id: 3)]).Diet);

    [Fact]
    public void Of_Allergens_AreTheUnionOfTheKnownFlags()
    {
        var labels = RecipeLabels.Of([Of(DietLevel.Vegan, Allergens.Milk | Allergens.Eggs, 1), Of(DietLevel.Vegan, Allergens.Eggs | Allergens.Gluten, 2)]);

        Assert.Equal(Allergens.Milk | Allergens.Eggs | Allergens.Gluten, labels.Allergens);
    }

    [Fact]
    public void Of_ALineWithNoKnownDiet_LeavesTheDietOpen_AndIsNamedOnce()
    {
        var spice = Of(null, null, 7, "spice");

        var labels = RecipeLabels.Of([Of(DietLevel.Vegan, id: 1), spice, spice, Of(DietLevel.Vegetarian, id: 2)]);

        Assert.Null(labels.Diet);
        Assert.Equal([spice], labels.Unknown);
        Assert.False(labels.IsEmpty);
    }

    [Fact]
    public void Of_ALineWithKnownDietButNoKnownAllergens_IsNamed_AndKeepsTheDiet()
    {
        var labels = RecipeLabels.Of([Of(DietLevel.Vegan, null, 3, "paste"), Of(DietLevel.Vegan, Allergens.Milk, 4)]);

        Assert.Equal(DietLevel.Vegan, labels.Diet);
        Assert.Equal(Allergens.Milk, labels.Allergens);
        Assert.Equal(["paste"], labels.Unknown.Select(line => line.NameEn));
    }

    [Fact]
    public void Of_AKnownMeatLine_GivesMeat_EvenWithAnUnknownLine() =>
        Assert.Equal(DietLevel.Meat, RecipeLabels.Of([Of(DietLevel.Meat, id: 1), Of(null, null, 2)]).Diet);

    [Fact]
    public void Of_AKnownFishLine_WithAnUnknownLine_LeavesTheDietOpen() =>
        Assert.Null(RecipeLabels.Of([Of(DietLevel.Fish, id: 1), Of(null, null, 2)]).Diet);

    [Fact]
    public void Of_NoLines_IsEmpty()
    {
        var labels = RecipeLabels.Of([]);

        Assert.True(labels.IsEmpty);
        Assert.Null(labels.Diet);
    }
}

using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class RecipeDietTests
{
    private static IngredientName Of(DietLevel? diet) => new(1, "x", null, "x", null, diet);

    [Fact]
    public void Of_AllVegan_IsVegan() =>
        Assert.Equal(VariationCode.Vegan, RecipeDiet.Of([Of(DietLevel.Vegan), Of(DietLevel.Vegan)]));

    [Fact]
    public void Of_OneVegetarianAmongVegan_IsVegetarian() =>
        Assert.Equal(VariationCode.Vegetarian, RecipeDiet.Of([Of(DietLevel.Vegan), Of(DietLevel.Vegetarian), Of(DietLevel.Vegan)]));

    [Theory]
    [InlineData(DietLevel.Fish)]
    [InlineData(DietLevel.Meat)]
    public void Of_OneFishOrMeatIngredient_HasNoIcon(DietLevel strictest) =>
        Assert.Null(RecipeDiet.Of([Of(DietLevel.Vegan), Of(strictest), Of(DietLevel.Vegetarian)]));

    [Fact]
    public void Of_OneIngredientWithNoKnownDiet_HasNoIcon() =>
        Assert.Null(RecipeDiet.Of([Of(DietLevel.Vegan), Of(null)]));

    [Fact]
    public void Of_NoIngredients_HasNoIcon() =>
        Assert.Null(RecipeDiet.Of([]));
}

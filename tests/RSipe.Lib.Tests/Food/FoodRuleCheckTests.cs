using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using static RSipe.Lib.Tests.Food.FoodKit;

namespace RSipe.Lib.Tests.Food;

public sealed class FoodRuleCheckTests
{
    [Fact]
    public void Of_NoRules_EveryIngredientFits()
    {
        Assert.Equal(FoodRuleStatus.Fits, FoodRuleCheck.Of(FoodRules.None, Chicken).Status);
        Assert.Equal(FoodRuleStatus.Fits, FoodRuleCheck.Of(FoodRules.None, Pesto).Status);
    }

    [Fact]
    public void Of_AvoidedIngredient_IsAvoid_ByName()
    {
        var check = FoodRuleCheck.Of(Rules(avoid: [Cumin]), Cumin);

        Assert.Equal(FoodRuleStatus.Avoid, check.Status);
        Assert.True(check.Named);
        Assert.Equal(Allergens.None, check.Allergens);
        Assert.False(check.BreaksDiet);
        Assert.Equal(FoodRuleStatus.Fits, FoodRuleCheck.Of(Rules(avoid: [Cumin]), Rice).Status);
    }

    [Fact]
    public void Of_AvoidedAllergen_IsAvoid_WithTheAllergensItHas()
    {
        var check = FoodRuleCheck.Of(Rules(allergens: Allergens.Milk | Allergens.Gluten), Butter);

        Assert.Equal(FoodRuleStatus.Avoid, check.Status);
        Assert.Equal(Allergens.Milk, check.Allergens);
        Assert.False(check.Named);
    }

    [Theory]
    [InlineData(DietLevel.Vegetarian, 3, FoodRuleStatus.Avoid)]
    [InlineData(DietLevel.Vegetarian, 2, FoodRuleStatus.Fits)]
    [InlineData(DietLevel.Vegetarian, 1, FoodRuleStatus.Fits)]
    [InlineData(DietLevel.Vegan, 2, FoodRuleStatus.Avoid)]
    [InlineData(DietLevel.Vegan, 1, FoodRuleStatus.Fits)]
    public void Of_Diet_AvoidsWhatTheDietDoesNotAllow(DietLevel diet, int ingredientDiet, FoodRuleStatus expected)
    {
        var ingredient = new RSipe.Lib.Recipes.IngredientName(50, "x", null, "x", null, (DietLevel)ingredientDiet, Allergens.None);

        var check = FoodRuleCheck.Of(Rules(diet: diet), ingredient);

        Assert.Equal(expected, check.Status);
        Assert.Equal(expected == FoodRuleStatus.Avoid, check.BreaksDiet);
    }

    [Fact]
    public void Of_VegetarianDiet_AvoidsFishAndMeat()
    {
        var fish = new RSipe.Lib.Recipes.IngredientName(51, "zalm", null, "salmon", null, DietLevel.Fish, Allergens.Fish);

        Assert.Equal(FoodRuleStatus.Avoid, FoodRuleCheck.Of(Rules(diet: DietLevel.Vegetarian), fish).Status);
        Assert.Equal(FoodRuleStatus.Avoid, FoodRuleCheck.Of(Rules(diet: DietLevel.Vegetarian), Chicken).Status);
    }

    [Fact]
    public void Of_UnknownAllergens_WithAnAllergenRule_IsCheck()
    {
        Assert.Equal(FoodRuleStatus.Check, FoodRuleCheck.Of(Rules(allergens: Allergens.Milk), Pesto).Status);
    }

    [Fact]
    public void Of_UnknownDiet_WithADiet_IsCheck()
    {
        Assert.Equal(FoodRuleStatus.Check, FoodRuleCheck.Of(Rules(diet: DietLevel.Vegan), Pesto).Status);
    }

    [Fact]
    public void Of_UnknownLabels_WithOnlyAnIngredientRule_Fit()
    {
        // Nothing in the rules needs the labels of pesto.
        Assert.Equal(FoodRuleStatus.Fits, FoodRuleCheck.Of(Rules(avoid: [Cumin]), Pesto).Status);
    }

    [Fact]
    public void Of_UnknownAllergens_ButABrokenDiet_IsAvoid()
    {
        var unknownAllergens = new RSipe.Lib.Recipes.IngredientName(52, "worst", null, "sausage", null, DietLevel.Meat);

        var check = FoodRuleCheck.Of(Rules(diet: DietLevel.Vegetarian, allergens: Allergens.Milk), unknownAllergens);

        Assert.Equal(FoodRuleStatus.Avoid, check.Status);
        Assert.True(check.BreaksDiet);
    }

    [Fact]
    public void Of_DislikedIngredient_IsDislike()
    {
        Assert.Equal(FoodRuleStatus.Dislike, FoodRuleCheck.Of(Rules(dislike: [Mushroom]), Mushroom).Status);
    }

    [Fact]
    public void Of_AvoidAndDislike_AvoidWins()
    {
        // An ingredient the member both avoids by an allergen and dislikes by name: only through the data, the API refuses it in both lists.
        var check = FoodRuleCheck.Of(Rules(allergens: Allergens.Gluten, dislike: [Bread]), Bread);

        Assert.Equal(FoodRuleStatus.Avoid, check.Status);
    }

    [Fact]
    public void Of_CheckAndDislike_CheckWins()
    {
        var check = FoodRuleCheck.Of(Rules(allergens: Allergens.Milk, dislike: [Pesto]), Pesto);

        Assert.Equal(FoodRuleStatus.Check, check.Status);
    }

    [Fact]
    public void Of_NoneAllergens_AreKnown_SoNoCheck()
    {
        Assert.Equal(FoodRuleStatus.Fits, FoodRuleCheck.Of(Rules(allergens: Allergens.Milk), Rice).Status);
    }
}

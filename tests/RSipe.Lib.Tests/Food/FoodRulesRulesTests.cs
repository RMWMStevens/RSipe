using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Tests.Food;

public sealed class FoodRulesRulesTests
{
    private static FoodRulesSave Save(DietLevel? diet = null, Allergens allergens = Allergens.None, int[]? avoid = null, int[]? dislike = null) =>
        new(diet, allergens, avoid ?? [], dislike ?? []);

    [Fact]
    public void AllAllergens_AreTheFourteen()
    {
        Assert.Equal(16383, (int)FoodRulesRules.AllAllergens);
    }

    [Fact]
    public void AValidSave_BreaksNoRule()
    {
        Assert.Null(FoodRulesRules.Check(Save(DietLevel.Vegan, Allergens.Milk | Allergens.Lupin, [1, 2], [3])));
        Assert.Null(FoodRulesRules.Check(Save()));
    }

    [Theory]
    [InlineData(DietLevel.Fish)]
    [InlineData(DietLevel.Meat)]
    [InlineData((DietLevel)99)]
    public void ADietThatIsNotVegetarianOrVegan_IsUnknown(DietLevel diet)
    {
        Assert.Equal(FoodRuleProblem.UnknownDiet, FoodRulesRules.Check(Save(diet)));
    }

    [Fact]
    public void AnUndefinedAllergen_IsUnknown()
    {
        Assert.Equal(FoodRuleProblem.UnknownAllergen, FoodRulesRules.Check(Save(allergens: (Allergens)(1 << 20))));
    }

    [Fact]
    public void MoreThanFiftyIngredientRules_AreTooMany()
    {
        var ids = Enumerable.Range(1, FoodRulesRules.IngredientsMax + 1).ToArray();

        Assert.Equal(FoodRuleProblem.TooMany, FoodRulesRules.Check(Save(avoid: ids[..30], dislike: ids[30..])));
        Assert.Null(FoodRulesRules.Check(Save(avoid: ids[..30], dislike: ids[30..FoodRulesRules.IngredientsMax])));
    }

    [Fact]
    public void ARepeatedIngredient_IsRefused_InOneList()
    {
        Assert.Equal(FoodRuleProblem.RepeatedIngredient, FoodRulesRules.Check(Save(avoid: [1, 1])));
        Assert.Equal(FoodRuleProblem.RepeatedIngredient, FoodRulesRules.Check(Save(dislike: [2, 2])));
    }

    [Fact]
    public void AnIngredientInBothLists_IsRefused()
    {
        Assert.Equal(FoodRuleProblem.InBothLists, FoodRulesRules.Check(Save(avoid: [1, 2], dislike: [2])));
    }
}

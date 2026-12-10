using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using static RSipe.Lib.Tests.Food.FoodKit;

namespace RSipe.Lib.Tests.Food;

public sealed class FitVariationTests
{
    // Original: rice, butter, chicken. Variations swap or leave out lines.
    private static RecipeDetails Recipe(params RecipeVariation[] variations) =>
        FoodKit.Recipe([Rice, Butter, Chicken], ["Cook."], variations);

    private static readonly RecipeVariation Vegan = Variation("Vegan", VariationCode.Vegan, [Replace(1, Margarine), Replace(2, Rice)]);
    private static readonly RecipeVariation Vegetarian = Variation("Vegetarian", VariationCode.Vegetarian, [Replace(2, Rice)]);
    private static readonly RecipeVariation DairyFree = Variation("Dairy free", VariationCode.DairyFree, [LeaveOut(1)]);
    private static readonly RecipeVariation Spicy = Variation("Spicy", VariationCode.Spicy, [LeaveOut(1)]);

    [Fact]
    public void Pick_NoLineToLeaveOut_StaysOnTheOriginal()
    {
        Assert.Equal(0, FitVariation.Pick(Rules(allergens: Allergens.Gluten), Recipe(Vegan, DairyFree), "en"));
    }

    [Fact]
    public void Pick_ANoRulesMember_StaysOnTheOriginal()
    {
        Assert.Equal(0, FitVariation.Pick(FoodRules.None, Recipe(Vegan), "en"));
    }

    [Fact]
    public void Pick_ContributedVariationThatFits_IsNotPickedOnItsOwn()
    {
        var contributed = new ContributedVariation(7, "Bo", false, false, false, Vegan, []);
        var recipe = Recipe(Spicy) with { ContributedVariations = [contributed] };

        Assert.Equal(0, FitVariation.Pick(Rules(diet: DietLevel.Vegan), recipe, "en"));
    }

    [Fact]
    public void Pick_VeganDiet_PicksTheVeganVariation()
    {
        Assert.Equal(2, FitVariation.Pick(Rules(diet: DietLevel.Vegan), Recipe(Vegetarian, Vegan), "en"));
    }

    [Fact]
    public void Pick_VegetarianDiet_PicksTheFirstOfVegetarianAndVegan_InTheAuthorsOrder()
    {
        Assert.Equal(1, FitVariation.Pick(Rules(diet: DietLevel.Vegetarian), Recipe(Vegetarian, Vegan), "en"));
        Assert.Equal(1, FitVariation.Pick(Rules(diet: DietLevel.Vegetarian), Recipe(Vegan, Vegetarian), "en"));
    }

    [Fact]
    public void Pick_AvoidedMilk_PicksDairyFree()
    {
        // The original has butter (milk). The dairy free variation leaves it out.
        Assert.Equal(1, FitVariation.Pick(Rules(allergens: Allergens.Milk), Recipe(DairyFree), "en"));
    }

    [Fact]
    public void Pick_AVariationWithAnotherCode_IsNotPicked_EvenWhenItFixesTheLine()
    {
        Assert.Equal(0, FitVariation.Pick(Rules(allergens: Allergens.Milk), Recipe(Spicy), "en"));
    }

    [Fact]
    public void Pick_AVariationThatDoesNotLeaveFewerLines_IsNotPicked()
    {
        // It has the right code, but it only swaps the rice, so the butter and the chicken stay.
        var nothing = Variation("Vegan", VariationCode.Vegan, [Replace(0, Rice)]);

        Assert.Equal(0, FitVariation.Pick(Rules(diet: DietLevel.Vegan), Recipe(nothing), "en"));
    }

    [Fact]
    public void Pick_AVariationThatFixesNothing_IsSkipped_ForTheNextOneThatFits()
    {
        var nothing = Variation("Vegetarian", VariationCode.Vegetarian, [Replace(0, Rice)]);

        Assert.Equal(2, FitVariation.Pick(Rules(diet: DietLevel.Vegetarian), Recipe(nothing, Vegan), "en"));
    }
}

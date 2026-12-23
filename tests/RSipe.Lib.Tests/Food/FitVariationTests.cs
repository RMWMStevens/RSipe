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
    public void Pick_AContributedVariationThatFits_IsPickedWhenNoAuthorsVariationFits()
    {
        var contributed = new ContributedVariation(7, "Bo", false, false, false, Vegan, []);
        var recipe = Recipe(Spicy) with { ContributedVariations = [contributed] };

        Assert.Equal(-7, FitVariation.Pick(Rules(diet: DietLevel.Vegan), recipe, "en"));
    }

    [Fact]
    public void Pick_ANAuthorsVariationThatFits_GoesBeforeAContributedOneThatLeavesFewerLines()
    {
        // The author's Vegan swaps only the chicken, so the butter stays avoided; the contributed one leaves no line.
        var half = Variation("Vegan", VariationCode.Vegan, [Replace(2, Rice)]);
        var contributed = new ContributedVariation(7, "Bo", false, false, false, Vegan, []);
        var recipe = Recipe(half) with { ContributedVariations = [contributed] };

        Assert.Equal(1, FitVariation.Pick(Rules(diet: DietLevel.Vegan), recipe, "en"));
    }

    [Fact]
    public void Pick_AContributedVariationWithAnotherCode_IsNotPicked_EvenWhenItFixesTheLine()
    {
        var contributed = new ContributedVariation(7, "Bo", false, false, false, Spicy, []);
        var recipe = Recipe() with { ContributedVariations = [contributed] };

        Assert.Equal(0, FitVariation.Pick(Rules(diet: DietLevel.Vegan), recipe, "en"));
    }

    [Fact]
    public void Pick_TheMembersOwnContributedVariation_OpensBeforeOnesTheServerSentFirst()
    {
        // The server sent the other member's variation first (better rated); the member's own opens all the same.
        var other = new ContributedVariation(7, "Bo", false, false, false, Vegan, []);
        var own = new ContributedVariation(8, "Cy", true, true, false, Vegan, []);
        var recipe = Recipe(Spicy) with { ContributedVariations = [other, own] };

        Assert.Equal(-8, FitVariation.Pick(Rules(diet: DietLevel.Vegan), recipe, "en"));
    }

    [Fact]
    public void Pick_TheMembersOwnContributedVariationThatDoesNotFit_LeavesTheNextOne()
    {
        // The own one has the right code but swaps the rice for rice, so no line is left out less.
        var own = new ContributedVariation(8, "Cy", true, true, false, Variation("Vegan", VariationCode.Vegan, [Replace(0, Rice)]), []);
        var other = new ContributedVariation(7, "Bo", false, false, false, Vegan, []);
        var recipe = Recipe(Spicy) with { ContributedVariations = [other, own] };

        Assert.Equal(-7, FitVariation.Pick(Rules(diet: DietLevel.Vegan), recipe, "en"));
    }

    [Fact]
    public void Pick_TwoOfTheMembersOwnContributedVariations_TheFirstInTheServersOrderOpens()
    {
        var first = new ContributedVariation(8, "Cy", true, true, false, Vegan, []);
        var second = new ContributedVariation(9, "Cy", true, true, false, Vegan, []);
        var recipe = Recipe(Spicy) with { ContributedVariations = [first, second] };

        Assert.Equal(-8, FitVariation.Pick(Rules(diet: DietLevel.Vegan), recipe, "en"));
    }

    [Fact]
    public void Pick_AContributedVariationThatNeedsAnUpdate_NeverOpensOnItsOwn()
    {
        // Its maker, the recipe's author and the admin still see it in the picker, but it never opens by itself.
        var marked = new ContributedVariation(7, "Bo", true, true, true, Vegan, []);
        var recipe = Recipe(Spicy) with { ContributedVariations = [marked] };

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

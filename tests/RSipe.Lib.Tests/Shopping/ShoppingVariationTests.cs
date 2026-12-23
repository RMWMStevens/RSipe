using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;
using RSipe.Lib.Swaps;
using RSipe.Lib.Tests.Food;
using static RSipe.Lib.Tests.Food.FoodKit;

namespace RSipe.Lib.Tests.Shopping;

/// <summary>A pick on the shopping list read as the recipe page reads it: its variation, with the member's swaps on top.</summary>
public sealed class ShoppingVariationTests
{
    private static readonly IngredientName PlantButter = new(22, "plantaardige boter", null, "plant butter", null, DietLevel.Vegan, Allergens.None);

    private static readonly CatalogueSwap[] Swaps =
    [
        new(1, Butter, PlantButter, 1, null, null, null, SupermarketSection.DairyEggs, false, new PackSize(250, Unit.Gram)),
    ];

    private static RecipeIngredientLine Of(IngredientName ingredient, decimal amount, Unit unit) =>
        new(amount, unit, ingredient, null, null, false, SupermarketSection.Other);

    // Rice, butter and chicken; "Vegan" swaps the chicken for mushrooms, "Quick" leaves the rice out.
    private static RecipeDetails Recipe(params RecipeVariation[] variations) =>
        ShoppingKit.Details(YieldUnit.People, 1, "Pilaf", 4, [Of(Rice, 300, Unit.Gram), Of(Butter, 100, Unit.Gram), Of(Chicken, 400, Unit.Gram)], variations);

    private static readonly RecipeVariation Vegan = FoodKit.Variation("Vegan", VariationCode.Vegan, [Replace(2, Mushroom)]);
    private static readonly RecipeVariation Quick = FoodKit.Variation("Quick", VariationCode.Other, [LeaveOut(0)]);

    private static ContributedVariation Contributed(int id, bool needsUpdate = false) =>
        new(id, "Bo", false, false, needsUpdate, FoodKit.Variation("Bo's", VariationCode.Other, [LeaveOut(1)]), []);

    [Fact]
    public void PickOf_TheOriginalWithSwapsOn_IsAsTheRecipeOpens_AnythingElseKeepsWhatWasShown()
    {
        var recipe = Recipe(Quick, Vegan) with { ContributedVariations = [Contributed(5)] };

        Assert.Equal(new ShoppingPick(1, 4), ShoppingVariation.PickOf(recipe, 4, RecipeVariations.Original, false));
        Assert.Equal(new ShoppingPick(1, 4, 0, null, true), ShoppingVariation.PickOf(recipe, 4, RecipeVariations.Original, true));
        Assert.Equal(new ShoppingPick(1, 4, 2, "Vegan"), ShoppingVariation.PickOf(recipe, 4, 2, false));
        Assert.Equal(new ShoppingPick(1, 4, 2, "Vegan", true), ShoppingVariation.PickOf(recipe, 4, 2, true));
        Assert.Equal(new ShoppingPick(1, 4, -5), ShoppingVariation.PickOf(recipe, 4, -5, false));
    }

    [Fact]
    public void Resolve_NoVariation_FollowsTheRulesAsTheRecipePageDoes()
    {
        var recipe = Recipe(Quick, Vegan);
        var pick = new ShoppingPick(1, 4);

        Assert.Equal((2, false), ShoppingVariation.Resolve(pick, recipe, Rules(diet: DietLevel.Vegan), "en"));
        Assert.Equal((RecipeVariations.Original, false), ShoppingVariation.Resolve(pick, recipe, Rules(), "en"));
        Assert.Equal((RecipeVariations.Original, false), ShoppingVariation.Resolve(pick, recipe, FoodRules.None, "en"));
    }

    [Fact]
    public void Resolve_NoVariation_OpensTheSameContributedVariationAsTheRecipePage()
    {
        // A recipe the week plan put on the list carries no variation, so the list follows the rules, as the page does.
        var contributed = new ContributedVariation(5, "Bo", false, false, false,
            FoodKit.Variation("Bo's vegan", VariationCode.Vegan, [Replace(2, Mushroom), LeaveOut(1)]), []);
        var recipe = Recipe() with { ContributedVariations = [contributed] };

        Assert.Equal((-5, false), ShoppingVariation.Resolve(new ShoppingPick(1, 4), recipe, Rules(diet: DietLevel.Vegan), "en"));
        Assert.Equal((RecipeVariations.Original, false), ShoppingVariation.Resolve(new ShoppingPick(1, 4), recipe, FoodRules.None, "en"));
    }

    [Fact]
    public void Resolve_Original_StaysTheOriginal_WhateverTheRules()
    {
        var pick = new ShoppingPick(1, 4, RecipeVariations.Original);

        Assert.Equal((RecipeVariations.Original, false), ShoppingVariation.Resolve(pick, Recipe(Vegan), Rules(diet: DietLevel.Vegan), "en"));
    }

    [Fact]
    public void Resolve_AnAuthorsVariation_IsFoundByNumberWhenTheNameIsTheSame()
    {
        var pick = new ShoppingPick(1, 4, 2, "Vegan");

        Assert.Equal((2, false), ShoppingVariation.Resolve(pick, Recipe(Quick, Vegan), FoodRules.None, "en"));
    }

    [Fact]
    public void Resolve_AnAuthorsVariationThatMoved_IsFoundByItsName()
    {
        var pick = new ShoppingPick(1, 4, 2, "Vegan");

        Assert.Equal((1, false), ShoppingVariation.Resolve(pick, Recipe(Vegan, Quick), FoodRules.None, "en"));
    }

    [Fact]
    public void Resolve_AnAuthorsVariationThatIsGone_FallsBackToTheOriginalAndSaysSo()
    {
        var pick = new ShoppingPick(1, 4, 2, "Vegan");

        Assert.Equal((RecipeVariations.Original, true), ShoppingVariation.Resolve(pick, Recipe(Quick), FoodRules.None, "en"));
        Assert.Equal((RecipeVariations.Original, true), ShoppingVariation.Resolve(pick, Recipe(Quick, Quick), FoodRules.None, "en"));
    }

    [Fact]
    public void Resolve_AContributedVariation_IsFoundByItsOwnNumber_AHiddenOneIsGone()
    {
        var recipe = Recipe() with { ContributedVariations = [Contributed(5)] };

        Assert.Equal((-5, false), ShoppingVariation.Resolve(new ShoppingPick(1, 4, -5), recipe, FoodRules.None, "en"));
        Assert.Equal((RecipeVariations.Original, true), ShoppingVariation.Resolve(new ShoppingPick(1, 4, -6), recipe, FoodRules.None, "en"));
        Assert.Equal((RecipeVariations.Original, true), ShoppingVariation.Resolve(new ShoppingPick(1, 4, -5), Recipe(), FoodRules.None, "en"));
    }

    [Fact]
    public void Apply_TheVariationWithTheMembersSwapsOnTop_AsTheRecipePageReadsIt()
    {
        var recipe = Recipe(Vegan);

        var result = ShoppingVariation.Apply(new ShoppingPick(1, 4, 1, "Vegan"), recipe, recipe, Rules(allergens: Allergens.Milk), Swaps, "en");

        Assert.Equal("Vegan", result.Applied.VariationName);
        Assert.Equal([Rice, PlantButter, Mushroom], result.Applied.PlainLines.Select(line => line.Ingredient));
        Assert.Equal((SupermarketSection.DairyEggs, new PackSize(250, Unit.Gram)), (result.Applied.PlainLines[1].ShopSection, result.Applied.PlainLines[1].Pack));
        Assert.Equal(PlantButter, Assert.Single(result.Applied.SwapsMade).To);
        Assert.False(result.VariationGone);
    }

    [Theory]
    [InlineData(true, false)]
    [InlineData(false, true)]
    public void Apply_SwapsOffOrNotLoaded_SumsTheVariationWithoutSwaps(bool swapsOff, bool rulesMissing)
    {
        var recipe = Recipe(Vegan);
        var rules = rulesMissing ? FoodRules.None : Rules(allergens: Allergens.Milk);
        var pick = new ShoppingPick(1, 4, 1, "Vegan", swapsOff);

        var result = ShoppingVariation.Apply(pick, recipe, recipe, rules, Swaps, "en");
        var swapsMissing = ShoppingVariation.Apply(new ShoppingPick(1, 4, 1, "Vegan"), recipe, recipe, Rules(allergens: Allergens.Milk), null, "en");

        Assert.Equal([Rice, Butter, Mushroom], result.Applied.PlainLines.Select(line => line.Ingredient));
        Assert.Equal([Rice, Butter, Mushroom], swapsMissing.Applied.PlainLines.Select(line => line.Ingredient));
        Assert.Empty(result.Applied.SwapsMade);
    }

    [Fact]
    public void Apply_AGoneVariation_SumsTheRecipeAsWritten_WithTheSwapsPerThePick()
    {
        var recipe = Recipe(Quick);

        var result = ShoppingVariation.Apply(new ShoppingPick(1, 4, 2, "Vegan"), recipe, recipe, Rules(allergens: Allergens.Milk), Swaps, "en");

        Assert.True(result.VariationGone);
        Assert.Equal(RecipeVariations.Original, result.Number);
        Assert.Null(result.Applied.VariationName);
        Assert.Equal([Rice, PlantButter, Chicken], result.Applied.PlainLines.Select(line => line.Ingredient));
    }

    [Fact]
    public void Apply_ATranslatedCopy_FindsTheVariationInTheSourceAndShowsTheCopy()
    {
        var source = Recipe(Vegan);
        var translated = source with { Name = "Pilav", Variations = [Vegan with { Name = "Vegaans" }] };

        var result = ShoppingVariation.Apply(new ShoppingPick(1, 4, 1, "Vegan"), source, translated, FoodRules.None, null, "nl");

        Assert.Equal(1, result.Number);
        Assert.Equal("Vegaans", result.Applied.VariationName);
        Assert.Equal("Pilav", result.Recipe.Name);
    }
}

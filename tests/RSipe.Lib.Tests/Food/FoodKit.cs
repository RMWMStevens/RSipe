using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Food;

/// <summary>Synthetic ingredients and recipes the food rule tests share.</summary>
internal static class FoodKit
{
    public static readonly IngredientName Rice = new(1, "rijst", null, "rice", null, DietLevel.Vegan, Allergens.None);
    public static readonly IngredientName Butter = new(2, "boter", null, "butter", null, DietLevel.Vegetarian, Allergens.Milk);
    public static readonly IngredientName Chicken = new(3, "kipfilet", null, "chicken breast", null, DietLevel.Meat, Allergens.None);
    public static readonly IngredientName Cumin = new(4, "komijn", null, "cumin", null, DietLevel.Vegan, Allergens.None);
    public static readonly IngredientName Pesto = new(5, "pesto", null, "pesto", null);
    public static readonly IngredientName Mushroom = new(6, "champignons", null, "mushrooms", null, DietLevel.Vegan, Allergens.None);
    public static readonly IngredientName Oil = new(7, "olie", null, "oil", null, DietLevel.Vegan, Allergens.None);
    public static readonly IngredientName Margarine = new(8, "margarine", null, "margarine", null, DietLevel.Vegan, Allergens.Soybeans);
    public static readonly IngredientName Bread = new(9, "brood", null, "bread", null, DietLevel.Vegan, Allergens.Gluten);

    public static FoodRules Rules(
        DietLevel? diet = null,
        Allergens allergens = Allergens.None,
        IngredientName[]? avoid = null,
        IngredientName[]? dislike = null) =>
        new(diet, allergens, avoid ?? [], dislike ?? []);

    public static RecipeIngredientLine Line(IngredientName ingredient) => new(1, Unit.None, ingredient, null, null, false);

    public static AppliedLine Applied(IngredientName ingredient) => new(Line(ingredient), AppliedLineKind.Base, null);

    public static RecipeVariation Variation(string name, VariationCode code, RecipeVariationChange[] changes) => new(name, changes, [], code);

    public static RecipeVariationChange Replace(int from, IngredientName to) => new(VariationChangeKind.Replace, from, Line(to));

    public static RecipeVariationChange LeaveOut(int from) => new(VariationChangeKind.LeaveOut, from, null);

    public static RecipeDetails Recipe(IngredientName[] lines, string[] steps, params RecipeVariation[] variations) => new(
        1, "Test recipe", null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList, SourceKind.Own, null, null, null,
        false, true, "Ann", 1,
        [.. lines.Select(Line)],
        [.. steps.Select(text => new RecipeStep(text, null, false))],
        variations,
        []);
}

using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

/// <summary>Synthetic ingredients and lines for the nutrition tests. The values are made up, not NEVO's.</summary>
internal static class NutritionKit
{
    public static readonly IngredientName Flour = Of(1, "flour", new IngredientNutrition(350m, 10m, 70m, 1m));

    public static readonly IngredientName Egg = Of(2, "egg", new IngredientNutrition(140m, 12.5m, 0.5m, 9.5m, GramsPerPiece: 50m));

    public static readonly IngredientName Honey = Of(3, "honey", new IngredientNutrition(300m, 0m, 80m, 0m, GramsPerCup: 340));

    public static readonly IngredientName Oil = Of(4, "oil", new IngredientNutrition(900m, 0m, 0m, 100m));

    /// <summary>An ingredient with no NEVO food linked.</summary>
    public static readonly IngredientName Dragon = Of(5, "dragon fruit powder", null);

    /// <summary>An ingredient with values but no weight for a piece.</summary>
    public static readonly IngredientName Lemon = Of(6, "lemon", new IngredientNutrition(30m, 1m, 6m, 0.3m));

    public static IngredientName Of(int id, string name, IngredientNutrition? nutrition) =>
        new(id, null, null, name, null, Nutrition: nutrition);

    public static RecipeIngredientLine Line(decimal? amount, Unit unit, IngredientName ingredient) =>
        new(amount, unit, ingredient, null, null, false);
}

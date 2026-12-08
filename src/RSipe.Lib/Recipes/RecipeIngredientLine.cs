namespace RSipe.Lib.Recipes;

/// <summary>An ingredient line of a recipe, as the recipe page shows it.</summary>
public sealed record RecipeIngredientLine(
    decimal? Amount,
    Unit Unit,
    IngredientName Ingredient,
    string? Section,
    string? Note,
    bool DontScale);

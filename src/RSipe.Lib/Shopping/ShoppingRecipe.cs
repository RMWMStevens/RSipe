using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>A loaded recipe on the shopping list, at the servings the cook picked.</summary>
public sealed record ShoppingRecipe(RecipeDetails Recipe, decimal Servings);

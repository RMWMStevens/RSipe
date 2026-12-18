using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>
/// A loaded recipe on the shopping list, at the servings the cook picked, as <see cref="Applied"/> reads it: the variation, with
/// the member's swaps on top. <see cref="VariationGone"/> is true when the pick named a variation the recipe no longer has.
/// </summary>
public sealed record ShoppingRecipe(RecipeDetails Recipe, decimal Servings, AppliedRecipe Applied, bool VariationGone = false);

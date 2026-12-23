using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>
/// A loaded recipe on the shopping list, at the servings the cook picked, as <see cref="Applied"/> reads it: the variation, with
/// the member's swaps on top. <see cref="VariationGone"/> is true when the recipe lacks the variation the pick named.
/// <see cref="Number"/> is the variation <see cref="Applied"/> reads, numbered as <see cref="RecipeVariations"/> counts them.
/// </summary>
public sealed record ShoppingRecipe(
    RecipeDetails Recipe, decimal Servings, AppliedRecipe Applied, bool VariationGone = false, int Number = RecipeVariations.Original);

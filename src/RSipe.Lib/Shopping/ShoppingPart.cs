using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>
/// What one recipe needs of an ingredient, at its servings. <see cref="Replaced"/> names what the recipe's variation or the
/// member's swaps put this ingredient in place of; empty when the recipe says it as written.
/// </summary>
public sealed record ShoppingPart(
    int RecipeId, string RecipeName, decimal Servings, int RecipeYield, YieldUnit YieldUnit, IReadOnlyList<ShoppingAmount> Amounts, IReadOnlyList<IngredientName> Replaced);

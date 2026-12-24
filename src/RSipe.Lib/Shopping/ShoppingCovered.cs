using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>
/// An ingredient of the recipes on the shopping list that is at home, so the list leaves it out:
/// <see cref="AtHome"/> is what is there, per unit. A tap puts the full amount on the list after all.
/// </summary>
public sealed record ShoppingCovered(
    IngredientName Ingredient,
    IReadOnlyList<ShoppingAmount> AtHome);

using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>
/// An ingredient of the recipes on the shopping list that is at home, in full or in part:
/// <see cref="AtHome"/> is what is there, per unit, and shows under "You have at home". A tap puts the
/// full amount on the list after all.
/// </summary>
public sealed record ShoppingCovered(
    IngredientName Ingredient,
    IReadOnlyList<ShoppingAmount> AtHome);

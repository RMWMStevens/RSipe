using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>
/// One ingredient on the list: its total, and what each recipe needs of it. <see cref="Packs"/> are the
/// whole packs that cover the total, empty when the ingredient has no pack size or no amount in its unit.
/// </summary>
public sealed record ShoppingLine(
    IngredientName Ingredient,
    SupermarketSection Section,
    bool IsStaple,
    IReadOnlyList<ShoppingAmount> Amounts,
    IReadOnlyList<ShoppingPart> Parts,
    ShoppingPacks? Packs = null);

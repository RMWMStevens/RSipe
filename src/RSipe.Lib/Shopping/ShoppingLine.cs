using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Shopping;

/// <summary>One ingredient on the list: its total, and what each recipe needs of it.</summary>
public sealed record ShoppingLine(
    IngredientName Ingredient,
    SupermarketSection Section,
    bool IsStaple,
    IReadOnlyList<ShoppingAmount> Amounts,
    IReadOnlyList<ShoppingPart> Parts);

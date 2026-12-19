using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Recipes;

/// <summary>
/// An ingredient line of a recipe, as the recipe page shows it. <see cref="ShopSection"/> and
/// <see cref="IsStaple"/> are the catalogue's supermarket section and pantry-staple flag for the
/// ingredient, for the shopping list; <see cref="Section"/> is the recipe's own heading ("for the sauce").
/// <see cref="Pack"/> is the catalogue's pack size, for the shopping list; empty for an ingredient without one.
/// <see cref="DaysFresh"/> is the catalogue's days fresh, for the week plan's freshness warning; empty for
/// an ingredient without a value.
/// </summary>
public sealed record RecipeIngredientLine(
    decimal? Amount,
    Unit Unit,
    IngredientName Ingredient,
    string? Section,
    string? Note,
    bool DontScale,
    SupermarketSection? ShopSection = null,
    bool IsStaple = false,
    PackSize? Pack = null,
    int? DaysFresh = null);

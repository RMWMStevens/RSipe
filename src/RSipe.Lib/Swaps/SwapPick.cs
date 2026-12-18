using RSipe.Lib.Food;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Swaps;

/// <summary>
/// Picks the swap for an ingredient and works out the new line. It serves the automatic swaps (the member's merged rules)
/// and "Make it vegan" (the rules of the code).
/// </summary>
public static class SwapPick
{
    /// <summary>
    /// Returns the first swap of <paramref name="ingredient"/>, in position order, whose new ingredient the rules neither avoid
    /// nor leave unchecked (an ingredient with no labels is a Check), or <see langword="null"/> when none fits.
    /// <paramref name="swaps"/> lists them by the ingredient they replace, each ingredient's in position order.
    /// </summary>
    public static CatalogueSwap? For(FoodRules rules, IReadOnlyList<CatalogueSwap> swaps, IngredientName ingredient)
    {
        foreach (var swap in swaps)
        {
            if (swap.From.Id == ingredient.Id && FoodRuleCheck.Of(rules, swap.To).Status is not (FoodRuleStatus.Avoid or FoodRuleStatus.Check))
                return swap;
        }

        return null;
    }

    /// <summary>
    /// Returns <paramref name="line"/> with the swap's ingredient. The amount is multiplied by the factor, in the swap's unit
    /// when it has one, else in the line's unit; a line with no amount stays without. The line takes the new ingredient's shop
    /// section, staple flag and pack size from the swap.
    /// </summary>
    public static RecipeIngredientLine Swapped(RecipeIngredientLine line, CatalogueSwap swap) => line with
    {
        Ingredient = swap.To,
        Amount = line.Amount is { } amount ? amount * swap.Factor : null,
        Unit = swap.Unit ?? line.Unit,
        ShopSection = swap.ToSection,
        IsStaple = swap.ToIsStaple,
        Pack = swap.ToPack,
    };
}

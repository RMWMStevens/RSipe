using RSipe.Lib.Food;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.Lib.Shopping;

/// <summary>
/// Reads a recipe on the shopping list as the recipe page shows it: the variation the pick names, with the member's swaps on top
/// (<see cref="RecipeSwaps"/>), the same code the recipe page uses.
/// </summary>
public static class ShoppingVariation
{
    /// <summary>
    /// Returns the pick for a recipe the cook adds from the recipe page, which shows variation number <paramref name="variation"/> of
    /// <paramref name="source"/> (the recipe as the API sent it). The original with the swaps on is "as the recipe opens", so the
    /// pick stays the 2 fields an older release reads (<see cref="ShoppingText"/>). Any other pick keeps the number, and for an
    /// author's variation its name.
    /// </summary>
    public static ShoppingPick PickOf(RecipeDetails source, decimal servings, int variation, bool swapsOff) =>
        variation == RecipeVariations.Original && !swapsOff
            ? new ShoppingPick(source.Id, servings)
            : new ShoppingPick(source.Id, servings, variation, variation >= 1 && variation <= source.Variations.Count ? source.Variations[variation - 1].Name : null, swapsOff);

    /// <summary>
    /// Returns the recipe of <paramref name="pick"/> as the list sums it.
    /// </summary>
    /// <param name="pick">The pick.</param>
    /// <param name="source">The recipe as the API sent it: the pick's variation is found in it, before any translation.</param>
    /// <param name="shown">The recipe as shown, the translated copy when the reader picked one; the same positions as <paramref name="source"/>.</param>
    /// <param name="rules">The member's merged food rules, or <see langword="null"/> when there are none: the recipe is not swapped and a pick with no variation reads as written.</param>
    /// <param name="swaps">The catalogue swaps, or <see langword="null"/> before they have arrived (or when they failed): no line is swapped then.</param>
    /// <param name="language">"nl" or "en".</param>
    public static ShoppingRecipe Apply(
        ShoppingPick pick, RecipeDetails source, RecipeDetails shown, FoodRules? rules, IReadOnlyList<CatalogueSwap>? swaps, string language)
    {
        var (number, gone) = Resolve(pick, source, rules, language);
        var applied = rules is null || swaps is null || pick.SwapsOff
            ? RecipeVariations.Apply(shown, number, language)
            : RecipeSwaps.Apply(shown, number, rules, swaps, language);
        return new ShoppingRecipe(shown, pick.Servings, applied, gone);
    }

    /// <summary>
    /// Returns the number of the variation the list sums for <paramref name="pick"/>, and whether the pick named one the recipe no
    /// longer has (the recipe as written then). An author's variation is matched by its number when the name there is the same,
    /// else by its name: the numbers are positions, so a new order must not change what is bought. A contributed one is matched
    /// by its number. A pick with no variation follows the rules, as the recipe page does (<see cref="FitVariation"/>).
    /// </summary>
    public static (int Number, bool Gone) Resolve(ShoppingPick pick, RecipeDetails source, FoodRules? rules, string language)
    {
        switch (pick.Variation)
        {
            case null:
                return (rules is null ? RecipeVariations.Original : FitVariation.Pick(rules, source, language), false);
            case RecipeVariations.Original:
                return (RecipeVariations.Original, false);
            case < 0 and var contributed:
                return RecipeVariations.Chosen(source, contributed) is null ? (RecipeVariations.Original, true) : (contributed, false);
        }

        var number = pick.Variation.Value;
        var name = pick.VariationName;
        if (number <= source.Variations.Count && (name is null || source.Variations[number - 1].Name == name))
            return (number, false);

        var index = name is null ? -1 : source.Variations.ToList().FindIndex(variation => variation.Name == name);
        return index >= 0 ? (index + 1, false) : (RecipeVariations.Original, true);
    }
}

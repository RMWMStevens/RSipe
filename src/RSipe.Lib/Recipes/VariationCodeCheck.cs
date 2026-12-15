using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Recipes;

/// <summary>
/// Checks the result of a variation against its code with the catalogue's labels. A warning only: the save goes
/// through, because a new ingredient has no labels until someone sets them.
/// </summary>
public static class VariationCodeCheck
{
    /// <summary>
    /// Returns each ingredient, once, that does not fit <paramref name="code"/>, or has no label for it. Vegan and
    /// Vegetarian look at the diet, Gluten free and Dairy free at the gluten and milk allergen tags. Spicy and Other
    /// have no check.
    /// </summary>
    public static IReadOnlyList<CodeMisfit> Misfits(VariationCode code, IEnumerable<IngredientName> ingredients)
    {
        var misfits = new List<CodeMisfit>();
        foreach (var ingredient in ingredients.DistinctBy(ingredient => ingredient.Id))
        {
            var fit = Fits(code, ingredient);
            if (fit != true)
            {
                misfits.Add(new CodeMisfit(ingredient, fit is null));
            }
        }

        return misfits;
    }

    /// <summary>
    /// What a code promises about the ingredients: the highest diet level they may have and the allergens they may
    /// not hold. A code with no promise (Spicy, Other) has neither. The table <see cref="Misfits"/> checks against
    /// and that <see cref="Food.FitVariation"/> reads to find the codes for a member's food rules.
    /// </summary>
    internal static (DietLevel? MaxDiet, Allergens Without) Guard(VariationCode code) => code switch
    {
        VariationCode.Vegan => (DietLevel.Vegan, Allergens.None),
        VariationCode.Vegetarian => (DietLevel.Vegetarian, Allergens.None),
        VariationCode.GlutenFree => (null, Allergens.Gluten),
        VariationCode.DairyFree => (null, Allergens.Milk),
        _ => (null, Allergens.None),
    };

    // True when the ingredient fits the code, false when it does not, null when it has no label for the code.
    private static bool? Fits(VariationCode code, IngredientName ingredient)
    {
        var (maxDiet, without) = Guard(code);
        if (maxDiet is { } highest)
            return ingredient.Diet is { } diet ? diet <= highest : null;
        if (without != Allergens.None)
            return ingredient.Allergens is { } allergens ? (allergens & without) == Allergens.None : null;

        return true;
    }
}

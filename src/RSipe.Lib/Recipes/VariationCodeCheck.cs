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
                misfits.Add(new CodeMisfit(ingredient, fit is null));
        }

        return misfits;
    }

    // True when the ingredient fits the code, false when it does not, null when it has no label for the code.
    private static bool? Fits(VariationCode code, IngredientName ingredient) => code switch
    {
        VariationCode.Vegan => ingredient.Diet is { } diet ? diet <= DietLevel.Vegan : null,
        VariationCode.Vegetarian => ingredient.Diet is { } diet ? diet <= DietLevel.Vegetarian : null,
        VariationCode.GlutenFree => ingredient.Allergens is { } allergens ? !allergens.HasFlag(Allergens.Gluten) : null,
        VariationCode.DairyFree => ingredient.Allergens is { } allergens ? !allergens.HasFlag(Allergens.Milk) : null,
        _ => true,
    };
}

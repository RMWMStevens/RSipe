using System.Linq.Expressions;
using RSipe.DAL.Entities;
using RSipe.Lib.Ingredients;

namespace RSipe.App.Food;

/// <summary>
/// The rules of the caller that the recipe list needs to mark and filter recipes in SQL: the diet, the
/// avoided allergens and the avoided ingredients (not the disliked ones: the list shows no mark for those).
/// </summary>
internal sealed class RuleLookup(DietLevel? diet, Allergens allergens, int[] avoidedIngredients)
{
    /// <summary>The caller has no diet and no avoid rule: no recipe breaks anything.</summary>
    public bool IsEmpty => diet is null && allergens == Allergens.None && avoidedIngredients.Length == 0;

    /// <summary>
    /// Returns what makes an ingredient line break the rules: an avoided ingredient, a known avoided
    /// allergen, or a known diet stricter than the caller's. An ingredient with no labels breaks nothing,
    /// so the filter keeps its recipe.
    /// </summary>
    public Expression<Func<RecipeIngredient, bool>> Breaks()
    {
        var level = diet;
        var avoidedAllergens = allergens;
        var avoided = avoidedIngredients;
        return line => avoided.Contains(line.IngredientId)
            // The null test is explicit: EF reads "unknown is not None" as true, and an unknown label must break nothing.
            || (avoidedAllergens != Allergens.None && line.Ingredient.Allergens != null && (line.Ingredient.Allergens & avoidedAllergens) != Allergens.None)
            || (level != null && line.Ingredient.Diet > level);
    }
}

using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Recipes;

/// <summary>The diet a recipe fits, from the diets of its ingredients.</summary>
public static class RecipeDiet
{
    /// <summary>
    /// Returns <see cref="VariationCode.Vegan"/> or <see cref="VariationCode.Vegetarian"/> when every
    /// ingredient has that diet or a stricter one, else <c>null</c>: an ingredient with no known diet (a
    /// new one) or a fish or meat ingredient gives no icon, and so does a recipe with no ingredients.
    /// </summary>
    public static VariationCode? Of(IEnumerable<IngredientName> ingredients) =>
        RecipeLabels.Of(ingredients).Diet switch
        {
            DietLevel.Vegan => VariationCode.Vegan,
            DietLevel.Vegetarian => VariationCode.Vegetarian,
            _ => null,
        };
}

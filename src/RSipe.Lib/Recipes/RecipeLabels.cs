using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Recipes;

/// <summary>
/// What the labels of a recipe's ingredients say about the recipe: its diet, its allergens, and the
/// ingredients whose labels are not known. The row of icons on the recipe page, in cooking mode, in print
/// and on the shared page shows this. Docs: docs/features/diet-and-allergen-icons.md.
/// </summary>
/// <param name="Diet">The least strict diet of the ingredients, or <c>null</c> when it is not certain.</param>
/// <param name="Allergens">The allergens of the ingredients with known labels.</param>
/// <param name="Unknown">The ingredients with no known diet or no known allergens, each once, in order of first use.</param>
public sealed record RecipeLabels(DietLevel? Diet, Allergens Allergens, IReadOnlyList<IngredientName> Unknown)
{
    /// <summary>True when the recipe has no ingredients: there is nothing to show.</summary>
    public bool IsEmpty => Diet is null && Allergens == Allergens.None && Unknown.Count == 0;

    /// <summary>
    /// Returns the labels of the recipe with these ingredients. The diet is the least strict known one
    /// (<see cref="DietLevel.Meat"/> is the least strict). An ingredient with no known diet leaves the diet
    /// open, unless a known ingredient has meat: nothing is less strict than that.
    /// </summary>
    public static RecipeLabels Of(IEnumerable<IngredientName> ingredients)
    {
        DietLevel? least = null;
        var diets = true;
        var allergens = Allergens.None;
        var unknown = new List<IngredientName>();
        foreach (var ingredient in ingredients)
        {
            if (ingredient.Diet is { } diet)
            {
                least = least is { } current && current > diet ? current : diet;
            }
            else
            {
                diets = false;
            }

            if (ingredient.Allergens is { } flags)
            {
                allergens |= flags;
            }

            if ((ingredient.Diet is null || ingredient.Allergens is null) && unknown.All(known => known.Id != ingredient.Id))
            {
                unknown.Add(ingredient);
            }
        }

        return new RecipeLabels(diets || least == DietLevel.Meat ? least : null, allergens, unknown);
    }
}

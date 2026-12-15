using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Swaps;

/// <summary>
/// Builds the variation behind "Make it vegan", "Make it vegetarian", "Make it dairy free" and "Make it gluten free": a
/// Replace change for each line the catalogue labels say breaks the code and that has a fitting swap. Nothing is saved:
/// the page opens the variation as a draft.
/// </summary>
public static class MakeVariation
{
    /// <summary>The codes that have a button, in the order the buttons show.</summary>
    public static IReadOnlyList<VariationCode> Codes { get; } = [VariationCode.Vegan, VariationCode.Vegetarian, VariationCode.DairyFree, VariationCode.GlutenFree];

    /// <summary>The variation the member is offered, and the ingredients that have no swap.</summary>
    public sealed record Made(RecipeVariation Variation, IReadOnlyList<IngredientName> NoSwap);

    /// <summary>
    /// Returns true when the recipe shows the button of <paramref name="code"/>: the author has no variation with that code yet,
    /// and the labels say a line breaks it. An ingredient with no label breaks nothing here, as in the food rules.
    /// </summary>
    public static bool Offered(RecipeDetails recipe, VariationCode code) =>
        Offered(recipe.Ingredients, recipe.Variations.Select(variation => variation.Code), code);

    /// <summary>The same for the lines and the variation codes a caller holds, such as the editor with a draft.</summary>
    public static bool Offered(IReadOnlyList<RecipeIngredientLine> lines, IEnumerable<VariationCode> authorsCodes, VariationCode code) =>
        RulesOf(code) is { } rules
        && authorsCodes.All(have => have != code)
        && lines.Any(line => FoodRuleCheck.Of(rules, line.Ingredient).Status == FoodRuleStatus.Avoid);

    /// <summary>Returns the rules a code promises, or <see langword="null"/> for a code with no button.</summary>
    public static FoodRules? RulesOf(VariationCode code) => code switch
    {
        VariationCode.Vegan => FoodRules.None with { Diet = DietLevel.Vegan },
        VariationCode.Vegetarian => FoodRules.None with { Diet = DietLevel.Vegetarian },
        VariationCode.DairyFree => FoodRules.None with { AvoidAllergens = Allergens.Milk },
        VariationCode.GlutenFree => FoodRules.None with { AvoidAllergens = Allergens.Gluten },
        _ => null,
    };

    /// <summary>
    /// Returns the variation named <paramref name="name"/> for <paramref name="code"/>: one change per breaking line with a
    /// fitting swap (the swap's tip is the line's note when the line has none), and the ingredients with no swap. At most
    /// <see cref="RecipeRules.VariationChangesMax"/> changes: lines past that count as having no swap.
    /// </summary>
    public static Made Build(RecipeDetails recipe, VariationCode code, string name, IReadOnlyList<CatalogueSwap> swaps, string language) =>
        Build(recipe.Ingredients, code, name, swaps, language);

    /// <summary>The same for the lines a caller holds, such as the editor with a draft.</summary>
    public static Made Build(IReadOnlyList<RecipeIngredientLine> lines, VariationCode code, string name, IReadOnlyList<CatalogueSwap> swaps, string language)
    {
        var rules = RulesOf(code) ?? FoodRules.None;
        var changes = new List<RecipeVariationChange>();
        var noSwap = new List<IngredientName>();
        for (var index = 0; index < lines.Count; index++)
        {
            var line = lines[index];
            if (FoodRuleCheck.Of(rules, line.Ingredient).Status != FoodRuleStatus.Avoid)
                continue;

            if (changes.Count < RecipeRules.VariationChangesMax && SwapPick.For(rules, swaps, line.Ingredient) is { } swap)
            {
                var swapped = SwapPick.Swapped(line, swap);
                changes.Add(new RecipeVariationChange(VariationChangeKind.Replace, index, string.IsNullOrWhiteSpace(swapped.Note) ? swapped with { Note = swap.Tip(language) } : swapped));
            }
            else if (!noSwap.Any(other => other.Id == line.Ingredient.Id))
            {
                noSwap.Add(line.Ingredient);
            }
        }

        return new Made(new RecipeVariation(name, changes, [], code), noSwap);
    }
}

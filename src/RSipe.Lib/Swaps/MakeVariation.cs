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
    /// <summary>The codes that Make it offers, in the order the options show.</summary>
    public static IReadOnlyList<VariationCode> Codes { get; } = [VariationCode.Vegan, VariationCode.Vegetarian, VariationCode.DairyFree, VariationCode.GlutenFree];

    /// <summary>The variation the member is offered, and the ingredients that have no swap.</summary>
    public sealed record Made(RecipeVariation Variation, IReadOnlyList<IngredientName> NoSwap);

    /// <summary>
    /// Returns true when <paramref name="code"/> can be made from the recipe: the author has no variation with that code yet,
    /// and the labels say a line breaks it. An ingredient with no label breaks nothing here, as in the food rules.
    /// </summary>
    public static bool Offered(RecipeDetails recipe, VariationCode code) =>
        Offered(recipe.Ingredients, recipe.Variations.Select(variation => variation.Code), code);

    /// <summary>
    /// Returns true when the recipe page offers <paramref name="code"/> to a reader: as <see cref="Offered(RecipeDetails, VariationCode)"/>,
    /// but a contributed variation with that code counts too, so no option is left for what exists already. For the recipe's
    /// author, one that needs an update does not count: the author makes their own in the editor.
    /// </summary>
    public static bool OfferedToReaders(RecipeDetails recipe, VariationCode code) =>
        Offered(
            recipe.Ingredients,
            recipe.Variations.Select(variation => variation.Code)
                .Concat(recipe.ContributedVariations
                    .Where(contributed => !(recipe.IsMine && contributed.NeedsUpdate))
                    .Select(contributed => contributed.Variation.Code)),
            code);

    /// <summary>The same for the lines and the variation codes a caller holds, such as the editor with a draft.</summary>
    public static bool Offered(IReadOnlyList<RecipeIngredientLine> lines, IEnumerable<VariationCode> authorsCodes, VariationCode code) =>
        RulesOf(code) is { } rules
        && authorsCodes.All(have => have != code)
        && lines.Any(line => FoodRuleCheck.Of(rules, line.Ingredient).Status == FoodRuleStatus.Avoid);

    /// <summary>Returns the codes the diet pill of the recipe page can lead to: none for vegan, else vegan and vegetarian (the offer drops a code that no line breaks).</summary>
    public static IReadOnlyList<VariationCode> ForDiet(DietLevel diet) => diet == DietLevel.Vegan ? [] : [VariationCode.Vegan, VariationCode.Vegetarian];

    /// <summary>Returns the codes the pill of an allergen can offer: milk dairy free, gluten gluten free, any other none.</summary>
    public static IReadOnlyList<VariationCode> ForAllergen(Allergens allergen) => allergen switch
    {
        Allergens.Milk => [VariationCode.DairyFree],
        Allergens.Gluten => [VariationCode.GlutenFree],
        _ => [],
    };

    /// <summary>Returns the rules a code promises, or <see langword="null"/> for a code that Make it does not offer.</summary>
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

using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>Finds the variation a recipe opens in for a member's food rules.</summary>
public static class FitVariation
{
    /// <summary>
    /// Returns the number of the variation to open (as <see cref="RecipeVariations.Apply"/> counts them),
    /// or <see cref="RecipeVariations.Original"/>. Only when the original has a line to leave out. A variation
    /// fits when its code matches the rules (Vegan for a vegan diet; Vegetarian or Vegan for a vegetarian
    /// diet; Gluten free for an avoided gluten; Dairy free for an avoided milk) and shows fewer lines to leave
    /// out than the original. The author's variations come first, in the author's order; then the contributed
    /// ones, the member's own first, each in the order the server sent (best rated first). A contributed variation
    /// that needs an update never opens on its own.
    /// </summary>
    public static int Pick(FoodRules rules, RecipeDetails recipe, string language)
    {
        var original = FoodRuleReport.Of(rules, RecipeVariations.Apply(recipe, RecipeVariations.Original, language).Lines);
        if (!original.HasAvoid)
            return RecipeVariations.Original;

        var codes = CodesFor(rules);
        for (var number = 1; number <= recipe.Variations.Count; number++)
        {
            if (!codes.Contains(recipe.Variations[number - 1].Code))
                continue;

            var shown = FoodRuleReport.Of(rules, RecipeVariations.Apply(recipe, number, language).Lines);
            if (shown.AvoidCount < original.AvoidCount)
                return number;
        }

        foreach (var contributed in OwnFirst(recipe.ContributedVariations))
        {
            if (contributed.NeedsUpdate || !codes.Contains(contributed.Variation.Code))
                continue;

            var shown = FoodRuleReport.Of(rules, RecipeVariations.Apply(recipe, contributed.Number, language).Lines);
            if (shown.AvoidCount < original.AvoidCount)
                return contributed.Number;
        }

        return RecipeVariations.Original;
    }

    // The member's own contributed variations first, each group in the order the server sent.
    private static IEnumerable<ContributedVariation> OwnFirst(IReadOnlyList<ContributedVariation> contributed) =>
        contributed.Where(variation => variation.IsMine).Concat(contributed.Where(variation => !variation.IsMine));

    private static HashSet<VariationCode> CodesFor(FoodRules rules)
    {
        // A code fits a vegan or vegetarian diet when its promise is as strict as the diet; a code fits an avoided
        // allergen when it promises to be without it. A fish or meat diet picks no code.
        var strictDiet = rules.Diet is DietLevel.Vegan or DietLevel.Vegetarian ? rules.Diet : null;
        var codes = new HashSet<VariationCode>();
        foreach (var code in Enum.GetValues<VariationCode>())
        {
            var (maxDiet, without) = VariationCodeCheck.Guard(code);
            if (maxDiet is { } highest && strictDiet is { } diet && highest <= diet)
            {
                codes.Add(code);
            }
            if (without != Allergens.None && rules.AvoidAllergens.HasFlag(without))
            {
                codes.Add(code);
            }
        }

        return codes;
    }
}

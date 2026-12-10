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
    /// out than the original. The first that fits, in the author's order, wins. Contributed variations are never
    /// picked: the author did not make them.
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

        return RecipeVariations.Original;
    }

    private static HashSet<VariationCode> CodesFor(FoodRules rules)
    {
        var codes = new HashSet<VariationCode>();
        if (rules.Diet == DietLevel.Vegan)
            codes.Add(VariationCode.Vegan);
        if (rules.Diet == DietLevel.Vegetarian)
        {
            codes.Add(VariationCode.Vegetarian);
            codes.Add(VariationCode.Vegan);
        }

        if (rules.AvoidAllergens.HasFlag(Allergens.Gluten))
            codes.Add(VariationCode.GlutenFree);
        if (rules.AvoidAllergens.HasFlag(Allergens.Milk))
            codes.Add(VariationCode.DairyFree);
        return codes;
    }
}

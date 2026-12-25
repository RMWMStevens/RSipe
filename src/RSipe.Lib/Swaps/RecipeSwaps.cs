using RSipe.Lib.Food;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Swaps;

/// <summary>
/// Swaps the avoided lines of a recipe for the member's merged rules, on top of the variation that is shown: the original,
/// the one the member picked, or the one that fits their rules (<see cref="FitVariation"/>).
/// </summary>
/// <remarks>
/// The swaps are an overlay on the shown variation's changes, so lines, step names and amounts follow the variation rules
/// (<see cref="RecipeVariations"/>): a base line the variation leaves alone gets a Replace change; a line the variation
/// replaces or adds is swapped inside its change; a left-out line is not shown, so it has no swap. A line that no swap fits is
/// left as it is, with its warning. The variation's name, code and own steps stay.
/// </remarks>
public static class RecipeSwaps
{
    /// <summary>
    /// Returns the recipe as variation number <paramref name="variation"/> reads it (<see cref="RecipeVariations.Apply"/>), with
    /// each avoided line swapped for its first fitting swap. It is the same recipe as <see cref="RecipeVariations.Apply"/> gives
    /// when the rules avoid nothing or no swap fits. <paramref name="language"/> is the one of the recipe's text on screen
    /// (the words swapped into the steps); <paramref name="tipLanguage"/> is the app's, for the swaps' tips, and is
    /// <paramref name="language"/> when left out.
    /// </summary>
    public static AppliedRecipe Apply(RecipeDetails recipe, int variation, FoodRules rules, IReadOnlyList<CatalogueSwap> swaps, string language, string? tipLanguage = null)
    {
        var plain = RecipeVariations.Apply(recipe, variation, language);
        if (!rules.HasAvoidRules || swaps.Count == 0)
            return plain;

        var shown = RecipeVariations.Chosen(recipe, variation);
        var own = shown?.Changes ?? [];
        var changes = new List<RecipeVariationChange>(own.Count);
        var marks = new Dictionary<int, LineSwap>();
        var made = new List<MadeSwap>();

        RecipeIngredientLine? TrySwap(RecipeIngredientLine line, int position)
        {
            if (FoodRuleCheck.Of(rules, line.Ingredient) is not { Status: FoodRuleStatus.Avoid } why
                || SwapPick.For(rules, swaps, line.Ingredient) is not { } swap)
            {
                return null;
            }

            var tip = swap.Tip(tipLanguage ?? language);
            marks[position] = new LineSwap(line, tip);
            if (!made.Any(other => other.From.Id == line.Ingredient.Id && other.To.Id == swap.To.Id))
            {
                made.Add(new MadeSwap(line.Ingredient, swap.To, why, tip));
            }

            return SwapPick.Swapped(line, swap);
        }

        foreach (var change in own)
        {
            var swapped = change.Kind is VariationChangeKind.Replace or VariationChangeKind.Add && change.To is { } to ? TrySwap(to, changes.Count) : null;
            changes.Add(swapped is null ? change : change with { To = swapped });
        }

        var touched = own.Where(change => change.Kind != VariationChangeKind.Add && change.FromLine is not null).Select(change => change.FromLine!.Value).ToHashSet();
        for (var index = 0; index < recipe.Ingredients.Count; index++)
        {
            if (!touched.Contains(index) && TrySwap(recipe.Ingredients[index], changes.Count) is { } swapped)
            {
                changes.Add(new RecipeVariationChange(VariationChangeKind.Replace, index, swapped));
            }
        }

        return made.Count == 0 ? plain : RecipeVariations.ApplyChanges(recipe, shown, changes, marks, language) with { Swapped = made };
    }
}

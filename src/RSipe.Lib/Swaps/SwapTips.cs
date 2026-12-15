using RSipe.Lib.Recipes;

namespace RSipe.Lib.Swaps;

/// <summary>Finds the step that shows the tip of a swap: the first step whose text names the swap's new ingredient.</summary>
public static class SwapTips
{
    /// <summary>
    /// Returns, for each step text, the swaps whose tip shows under it. A swap with no tip shows nowhere, and a tip shows once:
    /// under the first step that names its new ingredient (<see cref="IngredientMentions"/>, as the amounts in steps match).
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<MadeSwap>> Of(AppliedRecipe applied, IReadOnlyList<string> stepTexts)
    {
        var tips = applied.SwapsMade.Where(swap => !string.IsNullOrWhiteSpace(swap.Tip)).ToList();
        var result = Enumerable.Range(0, stepTexts.Count).Select(_ => new List<MadeSwap>()).ToList();
        if (tips.Count == 0)
            return result;

        var mentions = IngredientMentions.Of(applied.PlainLines.Select(line => CoverageIngredient.Of(line.Ingredient)));
        // Two ingredients can swap to the same new one: all their tips wait for the same step, and the same words show once.
        var pending = tips.GroupBy(swap => CoverageIngredient.Of(swap.To).Key, StringComparer.Ordinal)
            .ToDictionary(group => group.Key, group => group.DistinctBy(swap => swap.Tip).ToList(), StringComparer.Ordinal);
        for (var step = 0; step < stepTexts.Count && pending.Count > 0; step++)
        {
            foreach (var key in mentions.Find(stepTexts[step]).Select(mention => mention.Key).Distinct())
            {
                if (pending.Remove(key, out var swaps))
                {
                    result[step].AddRange(swaps);
                }
            }
        }

        return result;
    }
}

using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>
/// The steps of a save that still name an ingredient the admin removed: a line that was mapped to the replacement
/// (<see cref="RecipeOrchestrator.ResolveLinesAsync"/>) has the replacement's words in its steps, as an admin's remove
/// puts them, so the coverage check finds the ingredient and the typed word does not stay.
/// </summary>
internal static class RemovedWords
{
    /// <summary>Returns <paramref name="save"/> with the swaps made in its steps and its variations' steps.</summary>
    public static RecipeSave Rewrite(RecipeSave save, IReadOnlyList<WordSwap> swaps, IEnumerable<Ingredient> lines)
    {
        if (swaps.Count == 0)
            return save;

        var others = Others(lines);
        return save with
        {
            Steps = [.. save.Steps.Select(step => step with { Text = StepWords.Replace(step.Text, swaps, others) })],
            Variations = save.Variations?.Select(variation => variation with { Steps = Rewrite(variation.Steps, swaps, others) }).ToList(),
        };
    }

    /// <summary>Returns <paramref name="save"/> with the swaps made in its steps.</summary>
    public static ContributedVariationSave Rewrite(ContributedVariationSave save, IReadOnlyList<WordSwap> swaps, IEnumerable<Ingredient> lines)
    {
        return swaps.Count == 0 ? save : save with { Steps = Rewrite(save.Steps, swaps, Others(lines)) };
    }

    private static IReadOnlyList<RecipeVariationStep> Rewrite(IReadOnlyList<RecipeVariationStep> steps, IReadOnlyList<WordSwap> swaps, List<CoverageIngredient> others) =>
        [.. steps.Select(step => step with { Text = StepWords.Replace(step.Text, swaps, others) })];

    private static List<CoverageIngredient> Others(IEnumerable<Ingredient> lines) => [.. lines.Select(RecipeMapping.CoverageOf)];
}

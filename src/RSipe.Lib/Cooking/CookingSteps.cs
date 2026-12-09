using RSipe.Lib.Recipes;

namespace RSipe.Lib.Cooking;

/// <summary>
/// The steps of a recipe in the order the recipe page numbers them. For <see cref="StepLayout.PrepFirst"/>
/// that is the prep steps first, then the cook steps, each in the author's order; otherwise the
/// author's order. A step's number is its position here, starting at 1.
/// </summary>
public sealed class CookingSteps
{
    private CookingSteps(IReadOnlyList<AppliedStep> applied, int prepCount, bool grouped)
    {
        Applied = applied;
        Steps = [.. applied.Select(step => step.Step)];
        PrepCount = prepCount;
        Grouped = grouped;
    }

    public IReadOnlyList<RecipeStep> Steps { get; }

    /// <summary>The same steps with the marks of a variation (own step, swapped words), in the same order.</summary>
    public IReadOnlyList<AppliedStep> Applied { get; }

    public int Count => Steps.Count;

    /// <summary>True for a prep-first recipe: its steps are in a "Prep" and a "Cook" group.</summary>
    public bool Grouped { get; }

    /// <summary>The number of prep steps of a prep-first recipe, else 0.</summary>
    public int PrepCount { get; }

    /// <summary>The step with this number, from 1 to <see cref="Count"/>.</summary>
    public RecipeStep this[int number] => Steps[number - 1];

    public static CookingSteps Of(StepLayout layout, IReadOnlyList<RecipeStep> steps) =>
        Of(layout, steps.Select(step => new AppliedStep(step, false, [])).ToArray());

    /// <summary>The steps of a recipe as one variation reads them (<see cref="RecipeVariations.Apply"/>), numbered the same way.</summary>
    public static CookingSteps Of(StepLayout layout, IReadOnlyList<AppliedStep> steps)
    {
        if (layout != StepLayout.PrepFirst)
            return new CookingSteps(steps, 0, grouped: false);

        var prep = steps.Where(step => step.Step.IsPrep).ToArray();
        return new CookingSteps([.. prep, .. steps.Where(step => !step.Step.IsPrep)], prep.Length, grouped: true);
    }
}

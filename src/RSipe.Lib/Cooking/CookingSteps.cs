using RSipe.Lib.Recipes;

namespace RSipe.Lib.Cooking;

/// <summary>Which group a step is in on a recipe with prep steps listed first.</summary>
public enum CookingGroup
{
    /// <summary>The recipe has no groups: its steps are one list.</summary>
    None,
    Prep,
    Cook,
}

/// <summary>
/// The steps of a recipe in the order the recipe page numbers them. For <see cref="StepLayout.PrepFirst"/>
/// that is the prep steps first, then the cook steps, each in the author's order; otherwise the
/// author's order. A step's number is its position here, starting at 1.
/// </summary>
public sealed class CookingSteps
{
    private CookingSteps(IReadOnlyList<RecipeStep> steps, int prepCount, bool grouped)
    {
        Steps = steps;
        PrepCount = prepCount;
        Grouped = grouped;
    }

    public IReadOnlyList<RecipeStep> Steps { get; }

    public int Count => Steps.Count;

    /// <summary>True for a prep-first recipe: its steps are in a "Prep" and a "Cook" group.</summary>
    public bool Grouped { get; }

    /// <summary>The number of prep steps of a prep-first recipe, else 0.</summary>
    public int PrepCount { get; }

    /// <summary>The step with this number, from 1 to <see cref="Count"/>.</summary>
    public RecipeStep this[int number] => Steps[number - 1];

    public CookingGroup GroupOf(int number) =>
        !Grouped ? CookingGroup.None : number <= PrepCount ? CookingGroup.Prep : CookingGroup.Cook;

    public static CookingSteps Of(StepLayout layout, IReadOnlyList<RecipeStep> steps)
    {
        if (layout != StepLayout.PrepFirst)
            return new CookingSteps(steps, 0, grouped: false);

        var prep = steps.Where(step => step.IsPrep).ToArray();
        return new CookingSteps([.. prep, .. steps.Where(step => !step.IsPrep)], prep.Length, grouped: true);
    }
}

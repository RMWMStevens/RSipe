using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Recipes;

/// <summary>
/// Checks the contributed variations of a recipe against its lines and steps when the author saves
/// (<see cref="ContributedFit"/>): a pointer follows its line or step to the new position, and a variation that does
/// not fit, whose steps leave an ingredient out, or whose added steps pass the step limit with the recipe's, gets <see cref="Contribution.NeedsUpdateSince"/>.
/// </summary>
internal static class ContributionRefresh
{
    /// <summary>
    /// Sets the positions and the mark of each contribution for the recipe the author is saving: <paramref name="lines"/>
    /// and <paramref name="steps"/> are the save's. Needs the contributions loaded with their changes, steps and the
    /// ingredient of each change. It never refuses a save.
    /// </summary>
    public static void Run(IEnumerable<Contribution> contributions, IReadOnlyList<RecipeIngredient> lines, IReadOnlyList<RecipeStep> steps, DateTime now)
    {
        var copies = ContributionMapper.LinesOf(lines);
        var texts = steps.Select(step => step.Text.Trim()).ToList();
        var coverageLines = lines.Select(line => (CoverageIngredient?)RecipeMapping.CoverageOf(line.Ingredient)).ToList();
        foreach (var contribution in contributions)
        {
            var changes = contribution.Changes.OrderBy(change => change.Position).ToList();
            var own = contribution.Steps.OrderBy(step => step.Position).ToList();
            var fit = Check(changes, own, copies, texts);
            for (var index = 0; index < changes.Count; index++)
            {
                changes[index].FromLine = fit.FromLines[index];
            }
            for (var index = 0; index < own.Count; index++)
            {
                own[index].ReplacesStep = fit.ReplacesSteps[index];
                own[index].AfterStep = fit.AfterSteps[index];
            }

            // A pointer without a place makes the coverage check meaningless: the variation needs an update anyway.
            var needsUpdate = !fit.Fits || TooManySteps(steps.Count, own) || LeavesIngredientOut(coverageLines, steps, changes, own);
            // Only a save of the variation (by its creator or the admin) clears the mark, also when the author's change made it fit again.
            if (needsUpdate)
            {
                contribution.NeedsUpdateSince ??= now;
            }
        }
    }

    /// <summary>Returns where each pointer of the contribution goes in the recipe described by <paramref name="lines"/> and <paramref name="texts"/>.</summary>
    public static ContributedFitResult Check(
        List<ContributionChange> changes, List<ContributionStep> steps, IReadOnlyList<BaseLineCopy> lines, IReadOnlyList<string> texts) =>
        ContributedFit.Check(
            [.. changes.Select(change => new FitChange(
                change.FromLine,
                change.FromLine is null || change.WasIngredientId is not { } ingredient ? null : new BaseLineCopy(ingredient, change.WasAmount, change.WasUnit)))],
            [.. steps.Select(step => new FitStep(step.ReplacesStep, step.AfterStep, step.WasText))],
            lines,
            texts);

    // True when the recipe's steps and the steps the variation adds are more than a variation may show (RecipeRules.StepsMax): its creator's next save would fail.
    private static bool TooManySteps(int baseStepCount, List<ContributionStep> steps) =>
        !RecipeRules.StepsFit(baseStepCount, steps.Count(step => step.ReplacesStep is null));

    // True when an ingredient of the variation's result is named by none of the steps a reader of it has.
    internal static bool LeavesIngredientOut(
        IReadOnlyList<CoverageIngredient?> lines, IReadOnlyList<RecipeStep> baseSteps, List<ContributionChange> changes, List<ContributionStep> steps) =>
        RecipeRules.CheckVariationCoverage(
            lines,
            baseSteps,
            [(
                [.. changes.Select(change => new CoverageChange(change.Kind, change.FromLine, change.Ingredient is null ? null : RecipeMapping.CoverageOf(change.Ingredient)))],
                [.. steps.Select(ContributionMapper.StepOf)])]).Count > 0;
}

namespace RSipe.Lib.Recipes;

/// <summary>
/// Applies a variation to a recipe: what a reader of that variation sees. It works on the recipe as the
/// API returns it, so the recipe page, cooking mode, print and the editor's page 3 all show the same.
/// </summary>
public static class RecipeVariations
{
    /// <summary>The number that means the original recipe, with no variation.</summary>
    public const int Original = 0;

    /// <summary>
    /// Returns the recipe as variation number <paramref name="variation"/> reads it. The numbers count from 1
    /// in the author's order, and <see cref="Original"/> (0), or a number that no variation has, gives the
    /// recipe as written. <paramref name="language"/> ("nl" or "en") is the app's language: it decides
    /// which name of an ingredient a step's text takes when both languages match.
    /// </summary>
    /// <remarks>
    /// Ingredients: a replacement takes the place and the section of the line it replaces, a left-out line
    /// goes, and a line the variation brings in goes at the end of its section (at the end of the list when
    /// no line has that section). Steps: the base steps in order, a replaced step with the variation's text,
    /// and the variation's own steps after the base step they follow. In a base step's text, the name of a
    /// replaced ingredient is swapped for the new one, and the name of a left-out ingredient is dropped
    /// (<see cref="VariationText"/>).
    /// </remarks>
    public static AppliedRecipe Apply(RecipeDetails recipe, int variation, string language)
    {
        var chosen = variation >= 1 && variation <= recipe.Variations.Count ? recipe.Variations[variation - 1] : null;
        if (chosen is null)
        {
            return new AppliedRecipe(
                null,
                [.. recipe.Ingredients.Select(line => new AppliedLine(line, AppliedLineKind.Base, null))],
                [.. recipe.Steps.Select(step => new AppliedStep(step, false, []))]);
        }

        var lines = ApplyLines(recipe.Ingredients, chosen.Changes);
        var steps = ApplySteps(recipe, chosen, lines, language);
        return new AppliedRecipe(chosen.Name, lines, steps, chosen.Code);
    }

    /// <summary>
    /// Returns the variation an address names: <paramref name="number"/> when a recipe with <paramref name="count"/>
    /// variations has it, else the original.
    /// </summary>
    public static int Pick(int? number, int count) => number is { } picked && picked >= 1 && picked <= count ? picked : Original;

    /// <summary>
    /// Returns what rewrites a base step for a variation made of <paramref name="changes"/>, for a caller that
    /// holds the lines and changes but no whole recipe, such as the editor.
    /// </summary>
    public static VariationText Rewriter(IReadOnlyList<RecipeIngredientLine> baseLines, IReadOnlyList<RecipeVariationChange> changes, string language) =>
        VariationText.For(baseLines, ApplyLines(baseLines, changes), changes, language);

    private static List<AppliedLine> ApplyLines(IReadOnlyList<RecipeIngredientLine> baseLines, IReadOnlyList<RecipeVariationChange> changes)
    {
        var slots = baseLines.Select(line => (AppliedLine?)new AppliedLine(line, AppliedLineKind.Base, null)).ToList();
        var brought = new List<RecipeIngredientLine>();
        foreach (var change in changes)
        {
            var from = change.FromLine is { } line && line >= 0 && line < slots.Count ? line : -1;
            switch (change.Kind)
            {
                case VariationChangeKind.Replace when from >= 0 && change.To is { } to && slots[from] is { } original:
                    slots[from] = new AppliedLine(to with { Section = original.Line.Section }, AppliedLineKind.Replaced, original.Line.Ingredient);
                    break;
                case VariationChangeKind.LeaveOut when from >= 0:
                    slots[from] = null;
                    break;
                case VariationChangeKind.Add when change.To is { } to:
                    brought.Add(to);
                    break;
            }
        }

        var result = slots.OfType<AppliedLine>().ToList();
        foreach (var line in brought)
        {
            var last = result.FindLastIndex(other => other.Line.Section == line.Section);
            result.Insert(last >= 0 ? last + 1 : result.Count, new AppliedLine(line, AppliedLineKind.Added, null));
        }

        return result;
    }

    private static List<AppliedStep> ApplySteps(RecipeDetails recipe, RecipeVariation variation, IReadOnlyList<AppliedLine> lines, string language)
    {
        var baseSteps = recipe.Steps;
        var replaced = new Dictionary<int, RecipeVariationStep>();
        foreach (var step in variation.Steps.Where(step => step.ReplacesStep is not null))
            replaced.TryAdd(step.ReplacesStep!.Value, step);
        var own = variation.Steps.Where(step => step.ReplacesStep is null).ToList();

        var rewriter = VariationText.For(recipe.Ingredients, lines, variation.Changes, language);
        var result = new List<AppliedStep>(baseSteps.Count + own.Count);
        void AddAfter(int position)
        {
            foreach (var step in own.Where(step => (step.AfterStep ?? -1) == position))
                result.Add(Own(step, AddedStepIsPrep(baseSteps, recipe.StepLayout, position, step.IsPrep)));
        }

        AddAfter(-1);
        for (var index = 0; index < baseSteps.Count; index++)
        {
            if (replaced.TryGetValue(index, out var replacing))
                result.Add(Own(replacing, baseSteps[index].IsPrep));
            else if (rewriter.Rewrite(baseSteps[index]) is { } step)
                result.Add(step);

            AddAfter(index);
        }

        return result;
    }

    /// <summary>
    /// Returns <see langword="true"/> when the author's own prep switch decides the group of a variation step added
    /// after base step <paramref name="after"/> (-1 for before the first step) in the prep-first layout. That is
    /// only where Prep meets Cook: after the last prep step, or before the first step when it is a cook step.
    /// Everywhere else the step takes the group of the place it stands in, so the editor and the reader show it
    /// in the same place.
    /// </summary>
    public static bool AddedStepPicksGroup(IReadOnlyList<RecipeStep> baseSteps, int after)
    {
        if (after < 0)
            return baseSteps.Count == 0 || !baseSteps[0].IsPrep;

        return after >= baseSteps.Count || (baseSteps[after].IsPrep && (after + 1 >= baseSteps.Count || !baseSteps[after + 1].IsPrep));
    }

    private static bool AddedStepIsPrep(IReadOnlyList<RecipeStep> baseSteps, StepLayout layout, int after, bool own) =>
        (layout != StepLayout.PrepFirst || AddedStepPicksGroup(baseSteps, after)) ? own : (after < 0 || baseSteps[after].IsPrep);

    // The step in the group the caller worked out: the base step's group for a replacing step, or
    // AddedStepIsPrep for an added step.
    private static AppliedStep Own(RecipeVariationStep step, bool isPrep) =>
        new(new RecipeStep(step.Text, step.DurationMinutes, isPrep), true, []);
}

namespace RSipe.Lib.Recipes;

/// <summary>
/// The coverage check for one variation: the ingredients a reader of the variation has, and the steps
/// they read, go through <see cref="IngredientCoverage"/>. The client and the server both call this,
/// so the editor and the API agree.
/// </summary>
/// <remarks>
/// A replacement counts as named where the original or the new ingredient is named. An added ingredient
/// needs a step that names it, a base step or a step of the variation. A left-out ingredient needs
/// none. The other base ingredients still need a step: a replaced step can drop a mention.
/// </remarks>
public static class VariationCoverage
{
    /// <summary>
    /// Returns the ingredients of the variation, once each by key, in the order of the lines: the base
    /// lines (null for a line with no ingredient yet) with the changes applied, then the added ones.
    /// A replacement keeps the position of its line, under the key of the new ingredient, with the names
    /// of both. A change that points at no line is ignored: the rules report it.
    /// </summary>
    public static IReadOnlyList<CoverageIngredient> Ingredients(IReadOnlyList<CoverageIngredient?> baseLines, IEnumerable<CoverageChange> changes)
    {
        var slots = baseLines.ToList();
        var added = new List<CoverageIngredient>();
        foreach (var change in changes)
        {
            var from = change.FromLine is { } line && line >= 0 && line < slots.Count ? line : -1;
            switch (change.Kind)
            {
                case VariationChangeKind.Replace when from >= 0 && change.To is { } to:
                    slots[from] = slots[from] is { } original ? new CoverageIngredient(to.Key, [.. to.Names.Concat(original.Names).Distinct(StringComparer.Ordinal)]) : to;
                    break;
                case VariationChangeKind.LeaveOut when from >= 0:
                    slots[from] = null;
                    break;
                case VariationChangeKind.Add when change.To is { } to:
                    added.Add(to);
                    break;
            }
        }

        return Merge(slots.Concat(added).OfType<CoverageIngredient>());
    }

    /// <summary>
    /// Returns the texts of the steps a reader of the variation has: the base steps, a replaced one with
    /// the variation's text, and the variation's added steps.
    /// </summary>
    public static IReadOnlyList<string> StepTexts(IReadOnlyList<RecipeStep> baseSteps, IReadOnlyList<RecipeVariationStep> steps)
    {
        var replaced = new Dictionary<int, string>();
        foreach (var step in steps.Where(step => step.ReplacesStep is not null))
            replaced.TryAdd(step.ReplacesStep!.Value, step.Text ?? "");
        var texts = new List<string>(baseSteps.Count + steps.Count);
        for (var index = 0; index < baseSteps.Count; index++)
            texts.Add(replaced.TryGetValue(index, out var text) ? text : baseSteps[index].Text ?? "");
        texts.AddRange(steps.Where(step => step.ReplacesStep is null).Select(step => step.Text ?? ""));
        return texts;
    }

    /// <summary>Returns the keys of the ingredients of the variation that none of its steps names.</summary>
    public static IReadOnlyList<string> Missing(
        IReadOnlyList<CoverageIngredient?> baseLines,
        IReadOnlyList<RecipeStep> baseSteps,
        IReadOnlyList<CoverageChange> changes,
        IReadOnlyList<RecipeVariationStep> steps) =>
        Missing(Ingredients(baseLines, changes), baseLines, StepTexts(baseSteps, steps));

    /// <summary>
    /// Returns the keys of the given ingredients of the variation that none of the step texts names. The
    /// base lines take part in the matching like in <see cref="VariationText"/>: a left-out "red onion"
    /// keeps its words from "onion", so "onion" does not count as named by "the red onion".
    /// </summary>
    public static IReadOnlyList<string> Missing(IEnumerable<CoverageIngredient> ingredients, IReadOnlyList<CoverageIngredient?> baseLines, IEnumerable<string> stepTexts) =>
        IngredientCoverage.Missing(ingredients, stepTexts, baseLines.OfType<CoverageIngredient>());

    // One ingredient per key, with the names of every line of it.
    private static IReadOnlyList<CoverageIngredient> Merge(IEnumerable<CoverageIngredient> ingredients) =>
        [.. ingredients
            .GroupBy(ingredient => ingredient.Key, StringComparer.Ordinal)
            .Select(group => group.Count() == 1
                ? group.First()
                : new CoverageIngredient(group.Key, [.. group.SelectMany(ingredient => ingredient.Names).Distinct(StringComparer.Ordinal)]))];
}

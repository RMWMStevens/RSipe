namespace RSipe.Lib.Recipes;

/// <summary>
/// Checks a contributed variation against the recipe's lines and steps after the author saved. A change or a step
/// points at a base line or step by position, and keeps a copy of what stood there. A pointer whose copy is still at
/// its position stays. One whose copy moved goes with it when exactly one line or step has that copy. Any other pointer
/// has no place, and the variation needs an update.
/// </summary>
public static class ContributedFit
{
    public static ContributedFitResult Check(
        IReadOnlyList<FitChange> changes,
        IReadOnlyList<FitStep> steps,
        IReadOnlyList<BaseLineCopy> lines,
        IReadOnlyList<string> stepTexts)
    {
        // A line has at most one change, and a base step at most one replacement: a second pointer that lands on a taken place has none.
        var takenLines = new HashSet<int>();
        var fromLines = new List<int?>(changes.Count);
        var badChanges = new List<int>();
        for (var index = 0; index < changes.Count; index++)
        {
            var change = changes[index];
            if (change.FromLine is not { } from || change.Was is not { } was)
            {
                fromLines.Add(change.FromLine);
                continue;
            }

            var found = Find(from, was, lines);
            if (found is { } line && !takenLines.Add(line))
                found = null;

            fromLines.Add(found ?? from);
            if (found is null)
                badChanges.Add(index);
        }

        var takenReplaced = new HashSet<int>();
        var replaces = new List<int?>(steps.Count);
        var afters = new List<int?>(steps.Count);
        var badSteps = new List<int>();
        for (var index = 0; index < steps.Count; index++)
        {
            var step = steps[index];
            var pointer = step.ReplacesStep ?? step.AfterStep;
            // Before the first step has nothing to point at, so it always fits.
            var found = pointer is { } position && pointer != -1 ? FindStep(position, step.WasText ?? "", stepTexts) : pointer;
            if (step.ReplacesStep is not null && found is { } replaced && !takenReplaced.Add(replaced))
                found = null;

            if (found is null)
                badSteps.Add(index);
            replaces.Add(step.ReplacesStep is null ? null : found ?? step.ReplacesStep);
            afters.Add(step.AfterStep is null ? null : found ?? step.AfterStep);
        }

        return new ContributedFitResult(fromLines, replaces, afters, badChanges, badSteps);
    }

    /// <summary>Returns the position of the line that <paramref name="was"/> stands for, or <see langword="null"/> when no line or several lines do.</summary>
    public static int? Find(int position, BaseLineCopy was, IReadOnlyList<BaseLineCopy> lines) =>
        FindOne(position, lines.Count, index => lines[index] == was);

    /// <summary>Returns the position of the step with the text <paramref name="was"/>, or <see langword="null"/> when no step or several steps have it.</summary>
    public static int? FindStep(int position, string was, IReadOnlyList<string> texts)
    {
        var wanted = was.Trim();
        return FindOne(position, texts.Count, index => string.Equals(texts[index].Trim(), wanted, StringComparison.Ordinal));
    }

    // The old position when it still matches; else the only match.
    private static int? FindOne(int position, int count, Func<int, bool> matches)
    {
        if (position >= 0 && position < count && matches(position))
            return position;

        int? only = null;
        for (var index = 0; index < count; index++)
        {
            if (!matches(index))
                continue;

            if (only is not null)
                return null;

            only = index;
        }

        return only;
    }
}

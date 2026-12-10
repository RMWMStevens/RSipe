namespace RSipe.Lib.Recipes;

/// <summary>An ingredient line as a contributed variation saw it: the ingredient, the amount and the unit.</summary>
public readonly record struct BaseLineCopy(int IngredientId, decimal? Amount, Unit Unit);

/// <summary>A change of a contributed variation: the base line it points at by position, and the copy it was made for.</summary>
public readonly record struct FitChange(int? FromLine, BaseLineCopy? Was);

/// <summary>
/// A step of a contributed variation: the base step it replaces or follows by position (<c>AfterStep</c> is -1 for
/// before the first), and the text of that base step as it was when the variation was made.
/// </summary>
public readonly record struct FitStep(int? ReplacesStep, int? AfterStep, string? WasText);

/// <summary>
/// Where each pointer of a contributed variation goes in the recipe as it is now (<c>FromLines</c>,
/// <c>ReplacesSteps</c>, <c>AfterSteps</c>, one entry per change and per step), and which changes and steps
/// have no place (<c>BadChanges</c>, <c>BadSteps</c>, as positions in the variation). A pointer without a place keeps its
/// position.
/// </summary>
public sealed record ContributedFitResult(
    IReadOnlyList<int?> FromLines,
    IReadOnlyList<int?> ReplacesSteps,
    IReadOnlyList<int?> AfterSteps,
    IReadOnlyList<int> BadChanges,
    IReadOnlyList<int> BadSteps)
{
    public bool Fits => BadChanges.Count == 0 && BadSteps.Count == 0;
}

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
            fromLines.Add(found ?? from);
            if (found is null)
                badChanges.Add(index);
        }

        var replaces = new List<int?>(steps.Count);
        var afters = new List<int?>(steps.Count);
        var badSteps = new List<int>();
        for (var index = 0; index < steps.Count; index++)
        {
            var step = steps[index];
            var pointer = step.ReplacesStep ?? step.AfterStep;
            // Before the first step has nothing to point at, so it always fits.
            var found = pointer is { } position && pointer != -1 ? FindStep(position, step.WasText ?? "", stepTexts) : pointer;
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

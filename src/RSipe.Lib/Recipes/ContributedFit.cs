namespace RSipe.Lib.Recipes;

/// <summary>
/// Checks a contributed variation against the recipe's lines and steps after the author saved. A change or a step
/// points at a base line or step by position, and keeps a copy of what stood there. A pointer whose copy is still at
/// its position stays. One whose copy moved goes with it when exactly one line or step has that copy. A line takes at
/// most one change and a base step at most one replacing step, so a second pointer for the same place has none. Any
/// pointer without a place keeps its position, and the variation needs an update.
/// </summary>
public static class ContributedFit
{
    public static ContributedFitResult Check(
        IReadOnlyList<FitChange> changes,
        IReadOnlyList<FitStep> steps,
        IReadOnlyList<BaseLineCopy> lines,
        IReadOnlyList<string> stepTexts)
    {
        var changePlaces = Place(
            [.. changes.Select(change => change.FromLine is { } from && change.Was is { } was
                ? new Pointer(from, index => lines[index] == was, Exclusive: true, lines.Count)
                : null)]);
        var fromLines = new List<int?>(changes.Count);
        var badChanges = new List<int>();
        for (var index = 0; index < changes.Count; index++)
        {
            var change = changes[index];
            if (change.FromLine is null || change.Was is null)
            {
                fromLines.Add(change.FromLine);
                continue;
            }

            fromLines.Add(changePlaces[index] ?? change.FromLine);
            if (changePlaces[index] is null)
                badChanges.Add(index);
        }

        // Before the first step has nothing to point at, so it always fits. A base step has at most one replacement.
        var stepPlaces = Place(
            [.. steps.Select(step =>
            {
                var pointer = step.ReplacesStep ?? step.AfterStep;
                var wanted = (step.WasText ?? "").Trim();
                return pointer is { } position && position != -1
                    ? new Pointer(position, index => string.Equals(stepTexts[index].Trim(), wanted, StringComparison.Ordinal), Exclusive: step.ReplacesStep is not null, stepTexts.Count)
                    : null;
            })]);
        var replaces = new List<int?>(steps.Count);
        var afters = new List<int?>(steps.Count);
        var badSteps = new List<int>();
        for (var index = 0; index < steps.Count; index++)
        {
            var step = steps[index];
            var pointer = step.ReplacesStep ?? step.AfterStep;
            var found = pointer == -1 ? -1 : stepPlaces[index];
            if (found is null)
                badSteps.Add(index);
            replaces.Add(step.ReplacesStep is null ? null : found ?? step.ReplacesStep);
            afters.Add(step.AfterStep is null ? null : found ?? step.AfterStep);
        }

        return new ContributedFitResult(fromLines, replaces, afters, badChanges, badSteps);
    }

    private sealed record Pointer(int Position, Func<int, bool> Matches, bool Exclusive, int Count);

    // First the pointers whose copy is still at their position, then the ones that go to the only place with their copy.
    // An exclusive pointer takes its place alone: a second one that lands there has none (null).
    private static int?[] Place(IReadOnlyList<Pointer?> pointers)
    {
        var placed = new int?[pointers.Count];
        var taken = new HashSet<int>();
        for (var index = 0; index < pointers.Count; index++)
        {
            if (pointers[index] is { } pointer && pointer.Position >= 0 && pointer.Position < pointer.Count && pointer.Matches(pointer.Position)
                && (!pointer.Exclusive || taken.Add(pointer.Position)))
            {
                placed[index] = pointer.Position;
            }
        }

        for (var index = 0; index < pointers.Count; index++)
        {
            if (pointers[index] is { } pointer && placed[index] is null
                && FindOne(pointer.Position, pointer.Count, pointer.Matches) is { } found
                && (!pointer.Exclusive || taken.Add(found)))
            {
                placed[index] = found;
            }
        }

        return placed;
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

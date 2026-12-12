namespace RSipe.Lib.Recipes;

/// <summary>
/// The times the ready-in slider stops at. The steps grow: short times stay easy to set, and one very long
/// recipe in the list does not squeeze them. The slider's ends come from the shortest and the longest ready-in
/// time among the recipes, rounded out to a step (<see cref="Between"/>).
/// </summary>
public static class ReadySteps
{
    /// <summary>Every step, in minutes: 5 minutes up to 1 hour, 15 up to 2 hours, 30 up to 4 hours, whole hours up to 24 hours, whole days up to 7 days.</summary>
    public static IReadOnlyList<int> All { get; } = Build();

    /// <summary>
    /// The steps for a list whose ready-in times run from <paramref name="shortest"/> to <paramref name="longest"/>
    /// minutes: from the largest step that is at most <paramref name="shortest"/> to the smallest step that is
    /// at least <paramref name="longest"/>. A time under the first step starts at the first step, and one over
    /// the last step ends at the last. There are always at least two steps, so a track has two ends.
    /// </summary>
    public static IReadOnlyList<int> Between(int shortest, int longest)
    {
        var low = Math.Max(0, IndexOfLast(step => step <= shortest));
        var high = IndexOfFirst(step => step >= longest) is var found and >= 0 ? found : All.Count - 1;
        if (high <= low)
        {
            if (low < All.Count - 1)
                high = low + 1;
            else
                low = high - 1;
        }

        return All.Skip(low).Take(high - low + 1).ToArray();
    }

    /// <summary>
    /// The steps of the slider for a list with these ready-in <paramref name="times"/>, and the limits that are
    /// on (<paramref name="shortest"/>, <paramref name="longest"/>; <see langword="null"/> for none). A limit that
    /// is on stays one minute inside the ends, so its handle never sits on an end, where it would mean "no limit".
    /// Returns <see langword="null"/> when there is nothing to slide between: fewer than two different times and
    /// no limit on.
    /// </summary>
    public static IReadOnlyList<int>? ForList(IEnumerable<int> times, int? shortest, int? longest)
    {
        var range = times.ToList();
        if (range.Distinct().Count() < 2 && shortest is null && longest is null)
            return null;

        if (shortest is { } min)
            range.AddRange([min - 1, min]);
        if (longest is { } max)
            range.AddRange([max, max + 1]);
        return Between(range.Min(), range.Max());
    }

    /// <summary>
    /// The position in <paramref name="steps"/> of the step nearest to <paramref name="minutes"/>. A limit is a
    /// step already, so "nearest" is only a guard for a limit that is not on the steps shown.
    /// </summary>
    public static int NearestIndex(IReadOnlyList<int> steps, int minutes)
    {
        var best = 0;
        for (var index = 1; index < steps.Count; index++)
        {
            if (Math.Abs(steps[index] - minutes) < Math.Abs(steps[best] - minutes))
                best = index;
        }

        return best;
    }

    private static int IndexOfLast(Func<int, bool> match)
    {
        for (var index = All.Count - 1; index >= 0; index--)
        {
            if (match(All[index]))
                return index;
        }

        return -1;
    }

    private static int IndexOfFirst(Func<int, bool> match)
    {
        for (var index = 0; index < All.Count; index++)
        {
            if (match(All[index]))
                return index;
        }

        return -1;
    }

    private static int[] Build()
    {
        var steps = new List<int>();
        AddRange(steps, 5, 60, 5);
        AddRange(steps, 75, 120, 15);
        AddRange(steps, 150, 240, 30);
        AddRange(steps, 300, 24 * 60, 60);
        AddRange(steps, 2 * 24 * 60, RecipeRules.ReadyInMax, 24 * 60);
        return [.. steps];
    }

    private static void AddRange(List<int> steps, int from, int to, int by)
    {
        for (var minutes = from; minutes <= to; minutes += by)
            steps.Add(minutes);
    }
}

namespace RSipe.Lib.Cooking;

/// <summary>
/// The steps of a recipe that count as side work for the "Prep ahead" view of the recipe page. The author's
/// Prep list wins: a prep-first recipe with at least one prep step shows exactly those. Any other recipe
/// (imported, one list, a prep-first recipe with no prep step) gets the steps <see cref="PrepWords"/> finds.
/// </summary>
public sealed class PrepAhead
{
    private PrepAhead(IReadOnlyList<int> numbers, bool byWords)
    {
        Numbers = numbers;
        ByWords = byWords;
    }

    /// <summary>The numbers of the steps, as <see cref="CookingSteps"/> numbers them, in order.</summary>
    public IReadOnlyList<int> Numbers { get; }

    /// <summary>True when the words of the steps picked them, not the author's Prep list.</summary>
    public bool ByWords { get; }

    /// <summary>
    /// Returns the prep steps of the steps on screen. <c>IsPrep</c> on a one-list recipe is ignored (the editor keeps
    /// it when the author switches layout), as <see cref="CookingSteps.Of"/> ignores it.
    /// </summary>
    public static PrepAhead Of(CookingSteps steps)
    {
        if (steps.PrepCount > 0)
            return new PrepAhead([.. Enumerable.Range(1, steps.PrepCount)], byWords: false);

        var found = new List<int>();
        for (var number = 1; number <= steps.Count; number++)
        {
            if (PrepWords.IsPrepAhead(steps[number].Text))
            {
                found.Add(number);
            }
        }

        return new PrepAhead(found, byWords: true);
    }
}

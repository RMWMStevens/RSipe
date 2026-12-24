namespace RSipe.Lib.Food;

/// <summary>How many of the people eating don't like a recipe: a key of the "Suggested" order, after what was eaten in the last 4 weeks.</summary>
public static class DislikeCount
{
    /// <summary>
    /// The number of <paramref name="people"/> who don't like at least one of <paramref name="ingredients"/>, the
    /// ingredients of a recipe as written. A person counts once, whatever they dislike in it.
    /// </summary>
    /// <param name="people">The disliked ingredient ids of each person eating who counts, the member included.</param>
    public static int Of(IReadOnlyCollection<int> ingredients, IReadOnlyList<IReadOnlySet<int>> people) =>
        people.Count(disliked => ingredients.Any(disliked.Contains));
}

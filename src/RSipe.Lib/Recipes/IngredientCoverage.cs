namespace RSipe.Lib.Recipes;

/// <summary>
/// Finds the ingredients of a recipe that no step names. The matching rules are in
/// <see cref="IngredientMentions"/>.
/// </summary>
/// <remarks>
/// An ingredient whose names have no letter or digit (an emoji) can't be matched, so it never counts as
/// missing: otherwise its recipe could never be published. The client and the server both call this, so
/// the editor and the API agree.
/// </remarks>
public static class IngredientCoverage
{
    /// <summary>
    /// Returns the keys of the ingredients no step names, in the order the ingredients are given. An
    /// ingredient listed twice with the same key counts once. The names of <paramref name="alsoMatch"/>
    /// take part in the matching, so a longer name keeps its words from a shorter one, but they are never
    /// reported.
    /// </summary>
    public static IReadOnlyList<string> Missing(IEnumerable<CoverageIngredient> ingredients, IEnumerable<string> stepTexts, IEnumerable<CoverageIngredient>? alsoMatch = null)
    {
        var required = ingredients.ToList();
        var mentions = IngredientMentions.Of(alsoMatch is null ? required : required.Concat(alsoMatch));
        var requiredKeys = required.Select(ingredient => ingredient.Key).ToHashSet(StringComparer.Ordinal);
        var named = new HashSet<string>(StringComparer.Ordinal);
        foreach (var text in stepTexts)
        {
            foreach (var mention in mentions.Find(text))
            {
                named.Add(mention.Key);
            }
        }

        return [.. mentions.Matchable.Where(key => requiredKeys.Contains(key) && !named.Contains(key))];
    }
}

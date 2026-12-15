using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// Finds the catalogue ingredients that match what the member typed, for the picker of the recipe
/// editor and the picker of the filters.
/// </summary>
public static class IngredientMatch
{
    /// <summary>How many suggestions the pickers show at most.</summary>
    public const int Suggestions = 6;

    /// <summary>The ingredients that match, best first, at most <see cref="Suggestions"/>.</summary>
    /// <param name="catalogue">The catalogue to search.</param>
    /// <param name="query">What the member typed.</param>
    /// <param name="label">The text the member sees for an ingredient; shorter labels come first among equal matches.</param>
    /// <param name="sameName">True when an ingredient has the same name as the text, in either language.</param>
    /// <remarks>
    /// Names in either language match, ignoring case and accents: the same name first, then names that
    /// start with the text, then names that hold it.
    /// </remarks>
    public static IReadOnlyList<IngredientName> Find(
        IReadOnlyList<IngredientName> catalogue, string query, Func<IngredientName, string> label, out bool sameName)
    {
        sameName = false;
        var wanted = TextNormalizer.Normalize(query);
        if (wanted.Length == 0)
            return [];

        var matches = new List<(int Score, string Label, IngredientName Ingredient)>();
        foreach (var ingredient in catalogue)
        {
            var score = int.MaxValue;
            foreach (var name in new[] { ingredient.NameNl, ingredient.NameEn })
            {
                if (string.IsNullOrEmpty(name))
                    continue;
                var normalized = TextNormalizer.Normalize(name);
                if (normalized == wanted)
                {
                    score = 0;
                }
                else if (normalized.StartsWith(wanted, StringComparison.Ordinal))
                {
                    score = Math.Min(score, 1);
                }
                else if (normalized.Contains(wanted, StringComparison.Ordinal))
                {
                    score = Math.Min(score, 2);
                }
            }

            if (score == 0)
            {
                sameName = true;
            }
            if (score != int.MaxValue)
            {
                matches.Add((score, label(ingredient), ingredient));
            }
        }

        return matches
            .OrderBy(match => match.Score)
            .ThenBy(match => match.Label.Length)
            .ThenBy(match => match.Label, StringComparer.Ordinal)
            .Take(Suggestions)
            .Select(match => match.Ingredient)
            .ToList();
    }
}

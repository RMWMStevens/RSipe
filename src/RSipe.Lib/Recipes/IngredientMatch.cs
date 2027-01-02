using System.Runtime.CompilerServices;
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

    // A match on a search word ranks after every match on a name.
    private const int SearchWord = 3;

    // The names and search words of an ingredient, normalized once: a picker asks again at each keystroke.
    private static readonly ConditionalWeakTable<IngredientName, Normalized> Known = [];

    // Names holds the name and the plural in both languages.
    private sealed record Normalized(string[] Names, string[] Words);

    private static Normalized Normalize(IngredientName ingredient) => new(
        [.. new[] { ingredient.NameNl, ingredient.PluralNl, ingredient.NameEn, ingredient.PluralEn }.Select(name => TextNormalizer.Normalize(name ?? ""))],
        [.. ingredient.ShortWords.Select(word => TextNormalizer.Normalize(word))]);

    // 0 for the same text, 1 for a name that starts with it, 2 for one that holds it.
    private static int Score(string name, string wanted)
    {
        if (name.Length == 0)
            return int.MaxValue;
        if (name == wanted)
            return 0;
        if (name.StartsWith(wanted, StringComparison.Ordinal))
            return 1;
        return name.Contains(wanted, StringComparison.Ordinal) ? 2 : int.MaxValue;
    }

    /// <summary>The ingredients that match, best first, at most <see cref="Suggestions"/>.</summary>
    /// <param name="catalogue">The catalogue to search.</param>
    /// <param name="query">What the member typed.</param>
    /// <param name="label">The text the member sees for an ingredient; shorter labels come first among equal matches.</param>
    /// <param name="sameName">
    /// True when the text takes an ingredient on save: it is a name or plural, in either language, or a search word that only one
    /// ingredient has (<see cref="IngredientNames"/>).
    /// </param>
    /// <remarks>
    /// Names and plurals in either language match, ignoring case and accents: the same name first, then names that
    /// start with the text, then names that hold it. The search words (<see cref="IngredientName.ShortNames"/>)
    /// match the same way, after every ingredient whose own name matches.
    /// </remarks>
    public static IReadOnlyList<IngredientName> Find(
        IReadOnlyList<IngredientName> catalogue, string query, Func<IngredientName, string> label, out bool sameName)
    {
        sameName = false;
        var wanted = TextNormalizer.Normalize(query);
        if (wanted.Length == 0)
            return [];

        var matches = new List<(int Score, string Label, IngredientName Ingredient)>();
        var wordOwners = 0;
        foreach (var ingredient in catalogue)
        {
            var names = Known.GetValue(ingredient, Normalize);
            var score = names.Names.Min(name => Score(name, wanted));
            if (score == int.MaxValue)
            {
                foreach (var word in names.Words)
                {
                    var found = Score(word, wanted);
                    score = found == int.MaxValue ? score : Math.Min(score, found + SearchWord);
                }
            }

            if (score == 0)
            {
                sameName = true;
            }
            if (names.Words.Contains(wanted))
            {
                wordOwners++;
            }
            if (score != int.MaxValue)
            {
                matches.Add((score, label(ingredient), ingredient));
            }
        }

        sameName |= wordOwners == 1;
        return matches
            .OrderBy(match => match.Score)
            .ThenBy(match => match.Label.Length)
            .ThenBy(match => match.Label, StringComparer.Ordinal)
            .Take(Suggestions)
            .Select(match => match.Ingredient)
            .ToList();
    }
}

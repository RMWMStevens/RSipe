namespace RSipe.Lib.Recipes;

/// <summary>
/// The typo rule of the recipe search. A search word of 4 letters or more that is in no known word is corrected to the
/// nearest known words; a word that is known (a known word holds it) is never changed. The typed word is compared with
/// the start of each known word: one slip for 4 to 7 letters, two from 8 letters, and only the nearest words count. A
/// slip is a wrong, missing, extra or swapped letter. At most 3 corrections come back, in alphabetical order.
/// </summary>
/// <remarks>
/// All words are compared as <c>TextNormalizer</c> writes them. The rule was tried on the catalogue's words
/// (note 20261223-more-tags-and-filters): every made-up one-letter slip that matched nothing found its word.
/// </remarks>
public static class SearchWordCorrection
{
    /// <summary>The fewest letters a word needs before the rule looks at it.</summary>
    public const int MinLetters = 4;

    /// <summary>The most corrections one word gets.</summary>
    public const int WordsMax = 3;

    /// <summary>
    /// The corrections for <paramref name="words"/> (normalized, as <see cref="RecipeQuery.Words"/> gives them), against
    /// the known words (normalized). Each correction holds the typed word and its nearest known words, normalized; the
    /// caller maps them to the forms the reader sees.
    /// </summary>
    public static List<SearchCorrection> Of(IReadOnlyList<string> words, IReadOnlyList<string> known)
    {
        var corrections = new List<SearchCorrection>();
        foreach (var word in words)
        {
            if (word.Length < MinLetters || known.Any(known => known.Contains(word, StringComparison.Ordinal)))
            {
                continue;
            }

            var limit = word.Length < 8 ? 1 : 2;
            var best = limit;
            var found = new List<string>();
            foreach (var candidate in known)
            {
                var count = Slips(word, candidate, best);
                if (count < best)
                {
                    best = count;
                    found.Clear();
                    found.Add(candidate);
                }
                else if (count == best)
                {
                    found.Add(candidate);
                }
            }

            if (found.Count > 0)
            {
                corrections.Add(new SearchCorrection(word, [.. found.Order(StringComparer.Ordinal).Take(WordsMax)]));
            }
        }

        return corrections;
    }

    // The fewest slips that turn `typed` into the start of `word`, or limit + 1. The last row is minimized over all its
    // positions, so the known word may go on past the compared part (up to typed's length plus the limit).
    private static int Slips(string typed, string word, int limit)
    {
        var width = Math.Min(word.Length, typed.Length + limit);
        int[]? before = null;
        var last = new int[width + 1];
        for (var at = 0; at <= width; at++)
        {
            last[at] = at;
        }

        for (var row = 1; row <= typed.Length; row++)
        {
            var now = new int[width + 1];
            now[0] = row;
            for (var at = 1; at <= width; at++)
            {
                now[at] = Math.Min(last[at] + 1, Math.Min(now[at - 1] + 1, last[at - 1] + (typed[row - 1] == word[at - 1] ? 0 : 1)));
                if (row > 1 && at > 1 && typed[row - 1] == word[at - 2] && typed[row - 2] == word[at - 1])
                {
                    now[at] = Math.Min(now[at], before![at - 2] + 1);
                }
            }

            before = last;
            last = now;
        }

        var fewest = limit + 1;
        foreach (var value in last)
        {
            if (value < fewest)
            {
                fewest = value;
            }
        }

        return fewest;
    }
}

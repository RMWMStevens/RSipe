using RSipe.Lib.Text;

namespace RSipe.Lib.Accounts;

/// <summary>
/// The check question of the form to join: does the visitor know a member? The typed name matches a stored one when
/// every word of the stored name is a word in what was typed; capitals, accents, order and extra words don't count.
/// A word is a run of letters and digits. A stored name without a word never matches. See docs/features/join-requests.md.
/// </summary>
public static class KnowsName
{
    /// <summary>Returns true when <paramref name="typed"/> holds every word of <paramref name="stored"/>.</summary>
    public static bool Matches(string? stored, string? typed)
    {
        var words = WordsOf(stored);
        if (words.Count == 0)
        {
            return false;
        }

        var typedWords = WordsOf(typed).ToHashSet(StringComparer.Ordinal);
        return words.All(typedWords.Contains);
    }

    // The words of a name: runs of letters and digits, lower case and without accents, as TextNormalizer writes them.
    private static List<string> WordsOf(string? name)
    {
        var normalized = TextNormalizer.Normalize(name ?? "");
        var words = new List<string>();
        var start = -1;
        for (var index = 0; index < normalized.Length; index++)
        {
            if (char.IsLetterOrDigit(normalized[index]))
            {
                start = start < 0 ? index : start;
            }
            else if (start >= 0)
            {
                words.Add(normalized[start..index]);
                start = -1;
            }
        }

        if (start >= 0)
        {
            words.Add(normalized[start..]);
        }

        return words;
    }
}

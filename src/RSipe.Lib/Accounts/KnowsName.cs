using RSipe.Lib.Text;

namespace RSipe.Lib.Accounts;

/// <summary>
/// The check question of the form to join: does the visitor know a member? The typed name matches a stored one when
/// every word of the stored name is a word in what was typed; capitals, accents, order and extra words don't count.
/// A word is a run of letters and digits, with the combining marks of other scripts. A stored name without a word
/// never matches. See docs/features/join-requests.md.
/// </summary>
public static class KnowsName
{
    /// <summary>Returns true when <paramref name="typed"/> holds every word of <paramref name="stored"/>.</summary>
    public static bool Matches(string? stored, string? typed)
    {
        var words = WordSplit.SplitWords(TextNormalizer.Normalize(stored ?? ""));
        if (words.Count == 0)
        {
            return false;
        }

        var typedWords = WordSplit.SplitWords(TextNormalizer.Normalize(typed ?? "")).ToHashSet(StringComparer.Ordinal);
        return words.All(typedWords.Contains);
    }
}

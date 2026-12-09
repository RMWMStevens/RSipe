using System.Text;
using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// Finds the ingredients of a recipe that no step names. A step names an ingredient when one of the
/// ingredient's names stands in the step as whole words: "uien" for "ui", "onions" for "onion".
/// </summary>
/// <remarks>
/// Case and accents don't count, and a hyphen or apostrophe inside a word belongs to the word, so "ui"
/// is not in "uit" or "lente-ui", and "paprika's" is one word. A name of several words matches as a
/// phrase. Where names overlap, the longest wins: "rode ui" in a step is not also a mention of "ui".
/// A name with no letter or digit (an emoji) can't be matched, so that ingredient never counts as
/// missing: otherwise its recipe could never be published. The client and the server both call this, so the editor and the API agree.
/// </remarks>
public static class IngredientCoverage
{
    /// <summary>
    /// Returns the keys of the ingredients no step names, in the order the ingredients are given. An
    /// ingredient listed twice with the same key counts once.
    /// </summary>
    public static IReadOnlyList<string> Missing(IEnumerable<CoverageIngredient> ingredients, IEnumerable<string> stepTexts)
    {
        var keys = new List<string>();
        var checkable = new List<bool>();
        var phrases = new Dictionary<string, (string[] Words, List<int> Ingredients)>(StringComparer.Ordinal);
        var indexOfKey = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var ingredient in ingredients)
        {
            if (!indexOfKey.TryAdd(ingredient.Key, keys.Count))
                continue;

            keys.Add(ingredient.Key);
            checkable.Add(false);
            foreach (var name in ingredient.Names)
            {
                var words = Words(name);
                if (words.Count == 0)
                    continue;

                checkable[^1] = true;
                var phrase = string.Join(' ', words);
                if (!phrases.TryGetValue(phrase, out var known))
                    phrases[phrase] = known = ([.. words], []);
                known.Ingredients.Add(indexOfKey[ingredient.Key]);
            }
        }

        // The longest phrase first, so "rode ui" takes its words before "ui" can.
        var longestFirst = phrases.Values.OrderByDescending(phrase => phrase.Words.Length).ToList();
        var named = new bool[keys.Count];
        foreach (var text in stepTexts)
        {
            var words = Words(text);
            var used = new bool[words.Count];
            foreach (var (phrase, owners) in longestFirst)
            {
                for (var start = 0; start + phrase.Length <= words.Count; start++)
                {
                    if (!IsAt(words, used, start, phrase))
                        continue;

                    Array.Fill(used, true, start, phrase.Length);
                    foreach (var owner in owners)
                        named[owner] = true;
                    start += phrase.Length - 1;
                }
            }
        }

        return [.. keys.Where((_, index) => checkable[index] && !named[index])];
    }

    private static bool IsAt(List<string> words, bool[] used, int start, string[] phrase)
    {
        for (var offset = 0; offset < phrase.Length; offset++)
        {
            if (used[start + offset] || words[start + offset] != phrase[offset])
                return false;
        }

        return true;
    }

    // The words of a text, normalized: letters and digits, with a hyphen or an apostrophe kept when it
    // sits between two of them.
    private static List<string> Words(string text)
    {
        var normalized = TextNormalizer.Normalize(text.Replace('’', '\'').Replace('‘', '\'').Replace('ʼ', '\''));
        var words = new List<string>();
        var word = new StringBuilder();
        for (var index = 0; index < normalized.Length; index++)
        {
            var character = normalized[index];
            var inside = word.Length > 0 && index + 1 < normalized.Length && char.IsLetterOrDigit(normalized[index + 1]);
            if (char.IsLetterOrDigit(character) || (character is '-' or '\'' && inside))
            {
                word.Append(character);
                continue;
            }

            if (word.Length > 0)
            {
                words.Add(word.ToString());
                word.Clear();
            }
        }

        if (word.Length > 0)
            words.Add(word.ToString());
        return words;
    }
}

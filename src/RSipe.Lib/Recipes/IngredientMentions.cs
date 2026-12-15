using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// Finds where a step text names the ingredients of a recipe. A step names an ingredient when one of the
/// ingredient's names stands in the step as whole words: "uien" for "ui", "onions" for "onion".
/// </summary>
/// <remarks>
/// Case and accents don't count, and a hyphen or apostrophe inside a word belongs to the word, so "ui"
/// is not in "uit" or "lente-ui", and "paprika's" is one word. A name of several words matches as a
/// phrase. Where names overlap, the longest wins: "rode ui" in a step is not also a mention of "ui".
/// An ingredient's short words ("boter" for "roomboter") name it the same way, but a name of an ingredient
/// beats a short word that is the same words. A name with no letter or digit (an emoji) can't be matched. <see cref="IngredientCoverage"/> and the
/// amounts shown in steps (<see cref="StepAmounts"/>) both use this, so they agree on what a step names.
/// </remarks>
public sealed class IngredientMentions
{
    private readonly List<string> _keys = [];
    private readonly List<bool> _matchable = [];
    private readonly List<(string[] Words, List<int> Owners)> _longestFirst;

    private IngredientMentions(IEnumerable<CoverageIngredient> ingredients)
    {
        var phrases = new Dictionary<string, (string[] Words, List<int> Owners, List<int> ShortOwners)>(StringComparer.Ordinal);
        var indexOfKey = new Dictionary<string, int>(StringComparer.Ordinal);
        foreach (var ingredient in ingredients)
        {
            if (!indexOfKey.TryAdd(ingredient.Key, _keys.Count))
                continue;

            var owner = _keys.Count;
            _keys.Add(ingredient.Key);
            _matchable.Add(false);
            foreach (var (name, isShort) in ingredient.Names.Select(name => (name, false))
                         .Concat((ingredient.ShortNames ?? []).Select(name => (name, true))))
            {
                var words = Words(name).Select(word => word.Text).ToArray();
                if (words.Length == 0)
                    continue;

                _matchable[owner] = true;
                var phrase = string.Join(' ', words);
                if (!phrases.TryGetValue(phrase, out var known))
                {
                    phrases[phrase] = known = (words, [], []);
                }
                // An ingredient with the same name in both languages (broccoli) names the phrase twice.
                var owners = isShort ? known.ShortOwners : known.Owners;
                if (!owners.Contains(owner))
                {
                    owners.Add(owner);
                }
            }
        }

        // The longest phrase first, so "rode ui" takes its words before "ui" can. A phrase that is the name of an
        // ingredient belongs to the ingredients that have it as a name: a short word of another ingredient does not
        // take it ("ui" with "ui" and "rode ui" in the recipe). A phrase that is only a short word belongs to every
        // ingredient that has it ("kaas" with "geraspte kaas" and "parmezaanse kaas").
        _longestFirst = [.. phrases.Values
            .Select(phrase => (phrase.Words, Owners: phrase.Owners.Count > 0 ? phrase.Owners : phrase.ShortOwners))
            .OrderByDescending(phrase => phrase.Words.Length)];
    }

    /// <summary>
    /// The keys of the ingredients that have a name with a letter or digit, in the order the ingredients were
    /// given. An ingredient listed twice with the same key counts once.
    /// </summary>
    public IReadOnlyList<string> Matchable => [.. _keys.Where((_, index) => _matchable[index])];

    public static IngredientMentions Of(IEnumerable<CoverageIngredient> ingredients) => new(ingredients);

    /// <summary>
    /// Returns the mentions in <paramref name="text"/>, in the order they stand. A name that two
    /// ingredients share gives a mention for each, at the same place. Apart from those, no two mentions overlap.
    /// </summary>
    public IReadOnlyList<IngredientMention> Find(string text)
    {
        var words = Words(text);
        var used = new bool[words.Count];
        var found = new List<IngredientMention>();
        foreach (var (phrase, owners) in _longestFirst)
        {
            for (var start = 0; start + phrase.Length <= words.Count; start++)
            {
                if (!IsAt(words, used, start, phrase))
                    continue;

                Array.Fill(used, true, start, phrase.Length);
                var from = words[start].Start;
                var length = words[start + phrase.Length - 1].End - from;
                foreach (var owner in owners)
                {
                    found.Add(new IngredientMention(from, length, _keys[owner]));
                }
                start += phrase.Length - 1;
            }
        }

        return [.. found.OrderBy(mention => mention.Start)];
    }

    private static bool IsAt(List<Word> words, bool[] used, int start, string[] phrase)
    {
        for (var offset = 0; offset < phrase.Length; offset++)
        {
            if (used[start + offset] || words[start + offset].Text != phrase[offset])
                return false;
        }

        return true;
    }

    // A normalized word, and the characters of the original text it came from: End is past the last of them
    // and past any combining accent or invisible character that follows, so a cut there never splits a letter.
    internal readonly record struct Word(string Text, int Start, int End);

    // The words of a text, normalized: letters and digits, with a hyphen or an apostrophe kept when it
    // sits between two of them. Also used by PrepWords.
    internal static List<Word> Words(string text)
    {
        var origins = new List<int>(text.Length);
        var normalized = TextNormalizer.Normalize(text.Replace('’', '\'').Replace('‘', '\'').Replace('ʼ', '\''), origins);
        var words = new List<Word>();
        var wordStart = -1;
        void Close(int end)
        {
            if (wordStart < 0)
                return;

            var last = origins[end - 1] + 1;
            while (last < text.Length && TextNormalizer.IsIgnored(text[last]))
            {
                last++;
            }
            words.Add(new Word(normalized[wordStart..end], origins[wordStart], last));
            wordStart = -1;
        }

        for (var index = 0; index < normalized.Length; index++)
        {
            var character = normalized[index];
            var inside = wordStart >= 0 && index + 1 < normalized.Length && char.IsLetterOrDigit(normalized[index + 1]);
            if (char.IsLetterOrDigit(character) || (character is '-' or '\'' && inside))
            {
                if (wordStart < 0)
                {
                    wordStart = index;
                }
                continue;
            }

            Close(index);
        }

        Close(normalized.Length);
        return words;
    }
}

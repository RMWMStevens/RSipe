using RSipe.Lib.Text;

namespace RSipe.Lib.Cooking;

/// <summary>
/// Tells from the words of a step whether it is side work that can be done ahead (chopping, marinating,
/// preheating) and not cooking. Dutch and English lists are both used on every step: a step can be in either
/// language, and a translation is shown in the reader's. Case and accents don't count, and only whole words
/// match, so "hak" is not in "hakbijl".
/// </summary>
/// <remarks>
/// The lists hold the imperative, the infinitive and the stem of each verb ("snijd", "snijden", "snij"), not
/// the participle: "add the chopped onion" is cooking, not chopping. A word that is also another word is left
/// out: "was" (Dutch "wash" and "was"), "week", "cut" and "rasp". The English "fruit" is a known miss: it is
/// the Dutch cooking word, so "wash the fruit" stays under "All steps".
/// </remarks>
public static class PrepWords
{
    // Side work: the cook can do it before cooking starts. Each line is one kind of work.
    private static readonly HashSet<string> Prep = new(StringComparer.Ordinal)
    {
        // Cut
        "snijd", "snijden", "snij", "snipper", "snipperen", "hak", "hakken", "chop", "dice", "slice", "mince",
        // Marinate and soak
        "marineer", "marineren", "marinate", "weken", "inweken", "soak",
        // Peel, grate, weigh
        "schil", "schillen", "pel", "pellen", "raspen", "grate", "peel", "afwegen", "weeg", "weigh",
        // Thaw, rinse, wash
        "ontdooi", "ontdooien", "thaw", "defrost", "spoel", "spoelen", "rinse", "wassen", "wash",
    };

    // Preheating is side work whatever else the step says: "preheat the oven and bake" counts.
    private static readonly HashSet<string> Preheat = new(StringComparer.Ordinal)
    {
        "voorverwarmen", "voorverwarm", "preheat", "pre-heat",
    };

    // Words in a row that mean "preheat" ("heat the oven to 200 °C", "verwarm de oven op 200 °C"). "Heat the oil"
    // is cooking, so the oven has to follow.
    private static readonly string[][] PreheatPhrases =
    [
        ["heat", "the", "oven"],
        ["heat", "oven"],
        ["verwarm", "de", "oven"],
        ["verwarm", "oven"],
    ];

    // A step that cooks cannot be done ahead, even when it also has a side-work word ("chop the onion and fry it").
    // Serving is no side work either ("slice and serve").
    private static readonly HashSet<string> Cooking = new(StringComparer.Ordinal)
    {
        "bak", "bakken", "bakt", "bake", "baking", "kook", "koken", "kookt", "cook", "boil", "fruit", "fruiten",
        "stoof", "stoven", "rooster", "roosteren", "roast", "braad", "braden", "braise", "frituur", "frituren", "fry",
        "saute", "simmer", "sear", "grill", "grillen", "steam", "stoom", "serveer", "serve",
    };

    /// <summary>Returns true when the step is side work that can be done ahead and has no cooking in it.</summary>
    public static bool IsPrepAhead(string text)
    {
        var words = WordsOf(text);
        // "Verwarm de grill voor": the two words apart mean the same as "voorverwarm".
        var preheat = words.Any(Preheat.Contains) || (words.Contains("verwarm") && words.Contains("voor"))
            || PreheatPhrases.Any(phrase => Contains(words, phrase));
        if (preheat)
            return true;

        return words.Any(Prep.Contains) && !words.Any(Cooking.Contains);
    }

    private static bool Contains(List<string> words, string[] phrase)
    {
        for (var start = 0; start + phrase.Length <= words.Count; start++)
        {
            if (phrase.Select((word, offset) => words[start + offset] == word).All(same => same))
                return true;
        }

        return false;
    }

    // The normalized words of a text, in order: letters and digits, with a hyphen or an apostrophe kept inside a word.
    private static List<string> WordsOf(string text)
    {
        var normalized = TextNormalizer.Normalize(text.Replace('’', '\''));
        var words = new List<string>();
        var start = -1;
        for (var index = 0; index <= normalized.Length; index++)
        {
            var inWord = index < normalized.Length
                && (char.IsLetterOrDigit(normalized[index])
                    || (normalized[index] is '-' or '\'' && start >= 0 && index + 1 < normalized.Length && char.IsLetterOrDigit(normalized[index + 1])));
            if (inWord)
            {
                if (start < 0)
                    start = index;
                continue;
            }

            if (start >= 0)
                words.Add(normalized[start..index]);
            start = -1;
        }

        return words;
    }
}

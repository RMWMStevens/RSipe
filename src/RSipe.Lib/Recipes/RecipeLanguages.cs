namespace RSipe.Lib.Recipes;

/// <summary>
/// The language a recipe is written in: <c>nl</c> or <c>en</c>, the two languages of the app. It decides in which
/// language a new ingredient name is saved. No other language is stored.
/// </summary>
public static class RecipeLanguages
{
    public const string Dutch = "nl";

    public const string English = "en";

    /// <summary>The most characters a language code has: the column's length.</summary>
    public const int CodeMax = 2;

    // Words that only one of the two languages uses, so a count of them tells the language of a text. A word that both
    // languages use ("in", "is", "even", "pan", "oven") or that means something else in the other ("of" is Dutch for "or")
    // is left out.
    private static readonly HashSet<string> DutchWords = new(StringComparer.Ordinal)
    {
        "de", "het", "een", "en", "van", "met", "voor", "tot", "aan", "naar", "om", "te", "dan", "ook", "als", "bij", "uit",
        "door", "niet", "daarna", "gaar", "minuten", "minuut", "uur", "eetlepel", "theelepel", "snufje", "smaak",
        "voeg", "doe", "roer", "snijd", "kook", "bak", "laat", "meng", "schep", "verhit", "serveer", "kom", "zout", "peper",
    };

    private static readonly HashSet<string> EnglishWords = new(StringComparer.Ordinal)
    {
        "the", "and", "with", "to", "for", "until", "then", "into", "from", "add", "stir", "cook", "bake", "cut",
        "minutes", "minute", "hour", "hours", "tablespoon", "teaspoon", "pinch", "taste", "serve", "heat", "pour",
        "bowl", "salt", "pepper", "about", "well", "are",
    };

    // Words of French, which uses some of the Dutch words above ("de", "en", "te", "om", "als", "kom"). French is not a language
    // the app stores, so a text with these words gets no guess: it is not taken for Dutch. A word that Dutch or English
    // also use ("pour" is in the English list) is left out.
    private static readonly HashSet<string> FrenchWords = new(StringComparer.Ordinal)
    {
        "le", "la", "les", "des", "du", "et", "une", "dans", "avec", "sans", "sur", "ajouter", "ajoutez", "mélanger", "faire",
        "cuire", "sel", "poivre",
    };

    // One French word can be a name ("Le Creuset"): from this many on, the text is French.
    private const int FrenchWordsMin = 2;

    /// <summary>Returns true for <c>nl</c> and <c>en</c>.</summary>
    public static bool IsValid(string? language) => language is Dutch or English;

    /// <summary>Returns <paramref name="written"/> when it is a stored language other than <paramref name="page"/>, else <see langword="null"/>: the <c>lang</c> value a text needs on a page in another language.</summary>
    public static string? OtherThan(string? written, string page) => IsValid(written) && written != page ? written : null;

    /// <summary>
    /// Returns the code a language tag or name stands for: "en", "en-GB", "nl_NL", "Dutch" or "Nederlands" give <c>en</c> or
    /// <c>nl</c>. Returns <see langword="null"/> for another language and for no text.
    /// </summary>
    public static string? FromTag(string? tag)
    {
        var text = tag?.Trim().ToLowerInvariant();
        if (string.IsNullOrEmpty(text))
            return null;

        return text.Split('-', '_')[0] switch
        {
            "nl" or "nld" or "dut" or "dutch" or "nederlands" => Dutch,
            "en" or "eng" or "english" or "engels" => English,
            _ => null,
        };
    }

    /// <summary>
    /// Guesses the language of some texts (the lines and steps of a recipe) from words that only one language uses.
    /// Returns <see langword="null"/> when too few of them are found, both languages come close, or the text is French: the
    /// caller then takes the app's language.
    /// </summary>
    public static string? Guess(IEnumerable<string> texts)
    {
        var dutch = 0;
        var english = 0;
        var french = 0;
        foreach (var text in texts)
        {
            foreach (var word in Words(text))
            {
                dutch += DutchWords.Contains(word) ? 1 : 0;
                english += EnglishWords.Contains(word) ? 1 : 0;
                french += FrenchWords.Contains(word) ? 1 : 0;
            }
        }

        if (dutch + english < 3 || french >= FrenchWordsMin)
            return null;

        // The winner needs more than twice the other's count: a Dutch recipe with a few English words stays Dutch.
        if (dutch > english * 2)
            return Dutch;
        return english > dutch * 2 ? English : null;
    }

    // The lower-case words of a text: runs of letters.
    private static IEnumerable<string> Words(string text)
    {
        var start = -1;
        for (var index = 0; index <= text.Length; index++)
        {
            var isLetter = index < text.Length && char.IsLetter(text[index]);
            if (isLetter && start < 0)
            {
                start = index;
            }
            else if (!isLetter && start >= 0)
            {
                yield return text[start..index].ToLowerInvariant();
                start = -1;
            }
        }
    }
}

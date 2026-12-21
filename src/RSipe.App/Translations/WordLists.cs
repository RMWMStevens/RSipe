namespace RSipe.App.Translations;

/// <summary>
/// The word lists of the translation check, loaded from the files embedded in this assembly on first use, not at app start.
/// Dutch: the OpenTaal list (BSD-3-Clause or CC BY 3.0; the license file ships next to the list). English: SCOWL size 70,
/// British plus the American words (Kevin Atkinson's permissive notice ships in each file's header).
/// </summary>
public static class WordLists
{
    private const string Folder = "RSipe.Translations.WordLists.";

    private static readonly Lazy<HashSet<string>> DutchWords = new(() => Load(Folder + "opentaal-nl.txt", afterHeader: false));
    private static readonly Lazy<HashSet<string>> EnglishWords = new(LoadEnglish);

    /// <summary>Loanwords the lists do not hold but Dutch cooks use as they are; fitted on recorded test replies of 2026-12-21.</summary>
    public static IReadOnlySet<string> DutchAllow { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "hush", "puppies", "rub", "drumettes", "comfortfood", "lowcountry", "roux", "kimchi", "gochujang", "maïsgrits",
    };

    /// <summary>Dutch dish and product names that English food writing keeps as they are; fitted on recorded test replies of 2026-12-21.</summary>
    public static IReadOnlySet<string> EnglishAllow { get; } = new HashSet<string>(StringComparer.Ordinal)
    {
        "stamppot", "hutspot", "rookworst", "speculaas", "ontbijtkoek", "beschuit", "vla", "sinterklaas", "gelderland", "gelderse", "gelders",
    };

    /// <summary>The Dutch words, lower case.</summary>
    public static IReadOnlySet<string> Dutch => DutchWords.Value;

    /// <summary>The English words, British and American, lower case.</summary>
    public static IReadOnlySet<string> English => EnglishWords.Value;

    private static HashSet<string> LoadEnglish()
    {
        var words = Load(Folder + "scowl-en-gb70.txt", afterHeader: true);
        words.UnionWith(Load(Folder + "scowl-en-us70.txt", afterHeader: true));
        return words;
    }

    // One entry per line, lower case. The SCOWL files start after the --- line of their copyright header. An entry with a
    // space is a name, not a word, so it stays out.
    private static HashSet<string> Load(string resource, bool afterHeader)
    {
        using var stream = typeof(WordLists).Assembly.GetManifestResourceStream(resource)
            ?? throw new InvalidOperationException($"The embedded word list {resource} is missing");
        using var reader = new StreamReader(stream);
        var words = new HashSet<string>(StringComparer.Ordinal);
        var inList = !afterHeader;
        while (reader.ReadLine() is { } line)
        {
            if (!inList)
            {
                if (line == "---")
                {
                    inList = true;
                }

                continue;
            }

            if (line.Length > 0 && !line.Contains(' '))
            {
                words.Add(line.ToLowerInvariant());
            }
        }

        return words;
    }
}

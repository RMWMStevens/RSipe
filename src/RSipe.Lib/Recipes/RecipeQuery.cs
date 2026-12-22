using System.Globalization;
using System.Text;
using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// What the start screen and the Find page ask the recipe list for: a search text and filters. The client builds the
/// query string with <see cref="ToQueryString"/>, and the server reads it with <see cref="TryParse"/>.
/// A query with nothing set is the whole list.
/// </summary>
/// <param name="Text">What the member typed. It is ignored under <see cref="TextMin"/> letters and digits.</param>
/// <param name="Mine">Only the caller's recipes, drafts included.</param>
/// <param name="CookId">Only the published recipes of this member.</param>
/// <param name="Types">A recipe matches when it has any of these types; none means every type.</param>
/// <param name="ReadyMax">A recipe matches when it is ready in at most this many minutes.</param>
/// <param name="With">A recipe must have every one of these catalogue ingredients.</param>
/// <param name="Without">A recipe must have none of these catalogue ingredients.</param>
/// <param name="Fits">Leave out the recipes that break the caller's food rules (<see cref="RecipeSummary.BreaksRules"/>) with a line that no swap fits (<see cref="RecipeSummary.FitsWithSwaps"/>).</param>
/// <param name="ReadyMin">A recipe matches when it is ready in at least this many minutes. A recipe without a ready-in time never matches a ready-in limit.</param>
/// <param name="Scope">Which recipes the query starts from: every visible one, the start screen's (<see cref="RecipeScope.Home"/>) or those of members outside the caller's groups (<see cref="RecipeScope.Others"/>). Not a filter: it is not counted.</param>
/// <param name="Status">Only drafts or only published recipes (<see cref="RecipeStatus"/>).</param>
/// <param name="Seasons">A recipe matches when it has any of these seasons; none means no season filter.</param>
public sealed record RecipeQuery(
    string Text,
    bool Mine,
    int? CookId,
    RecipeTypes Types,
    int? ReadyMax,
    IReadOnlyList<int> With,
    IReadOnlyList<int> Without,
    bool Fits = false,
    int? ReadyMin = null,
    RecipeScope Scope = RecipeScope.All,
    RecipeStatus Status = RecipeStatus.Any,
    RecipeSeasons Seasons = RecipeSeasons.None)
{
    public const int TextMax = 100;

    /// <summary>The most words of a search text that count; each word adds a condition to the query.</summary>
    public const int WordsMax = 10;

    /// <summary>The fewest letters and digits a search text needs to count.</summary>
    public const int TextMin = 2;

    public const int IngredientsMax = 10;

    /// <summary>No search and no filter: the whole list.</summary>
    public static RecipeQuery Empty { get; } = new("", false, null, RecipeTypes.None, null, [], []);

    /// <summary>No search and no filter, on the start screen's recipes: the member's own, the ones they pinned or added and their groupmates'.</summary>
    public static RecipeQuery Home { get; } = Empty with { Scope = RecipeScope.Home };

    /// <summary>No search and no filter, on the published recipes of members outside the caller's groups: the Find page's list.</summary>
    public static RecipeQuery Others { get; } = Empty with { Scope = RecipeScope.Others };

    /// <summary>
    /// The words of the search text, normalized and without repeats, at most <see cref="WordsMax"/>; none
    /// when the words have fewer than <see cref="TextMin"/> letters and digits. A word is a run of letters
    /// and digits, with the combining marks of other scripts. Any other character ends it, such as a space,
    /// a comma, a hyphen, a quote or an emoji, so "kip, curry", "kip,curry" and "(kip) curry" give the
    /// words of "kip curry". Each word is part of the text the member typed, so a recipe that holds the
    /// typed text holds its words.
    /// </summary>
    public IReadOnlyList<string> Words
    {
        get
        {
            var all = SplitWords(TextNormalizer.Normalize(Text));
            return all.Sum(word => word.EnumerateRunes().Count(Rune.IsLetterOrDigit)) < TextMin
                ? []
                : all.Distinct(StringComparer.Ordinal).Take(WordsMax).ToArray();
        }
    }

    /// <summary>The number of filters that are on, as the chips show them: the ready-in range is one. The search text is not a filter.</summary>
    public int FilterCount =>
        (Mine || CookId is not null ? 1 : 0)
        + RecipeTypeOrder.Split(Types).Count()
        + RecipeSeasonOrder.Split(Seasons).Count()
        + (ReadyMax is null && ReadyMin is null ? 0 : 1)
        + With.Count
        + Without.Count
        + (Fits ? 1 : 0)
        + (Status == RecipeStatus.Any ? 0 : 1);

    /// <summary>True when the query changes the list: a search text with at least <see cref="TextMin"/> letters and digits, or any filter.</summary>
    public bool IsActive => Words.Count > 0 || FilterCount > 0;

    /// <summary>
    /// Reads the query-string values of <c>GET /api/v1/recipes</c>: <paramref name="by"/> is
    /// <c>mine</c>, <c>home</c>, <c>others</c> or a member id, the lists are ids and types are the flags as one number; <paramref name="fits"/>
    /// is <c>1</c> (or <c>0</c>, which is the same as none); <paramref name="ready"/> is the longest and
    /// <paramref name="readyMin"/> the shortest ready-in time, and the shortest is not more than the longest.
    /// Returns false, with a short reason, for a value that is too long, too many, out of range or malformed.
    /// The same for a <paramref name="status"/> other than <c>draft</c> or <c>published</c>.
    /// <paramref name="seasons"/> are flags as one number, like the types.
    /// </summary>
    public static bool TryParse(
        string? text, string? by, string? types, string? ready, string? with, string? without, string? fits, string? readyMin,
        string? status, string? seasons, out RecipeQuery query, out string? error)
    {
        query = Empty;
        error = null;

        text ??= "";
        if (text.Length > TextMax)
        {
            error = "q is too long";
            return false;
        }

        var mine = false;
        int? cook = null;
        var scope = RecipeScope.All;
        if (!string.IsNullOrEmpty(by))
        {
            if (by == "mine")
            {
                mine = true;
            }
            else if (by == "home")
            {
                scope = RecipeScope.Home;
            }
            else if (by == "others")
            {
                scope = RecipeScope.Others;
            }
            else if (TryParseId(by, out var id))
            {
                cook = id;
            }
            else
            {
                error = "by is not mine, home, others or a member id";
                return false;
            }
        }

        var typeFlags = RecipeTypes.None;
        if (!string.IsNullOrEmpty(types))
        {
            if (!int.TryParse(types, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                || number == 0 || ((RecipeTypes)number & ~RecipeTypeOrder.Defined) != 0)
            {
                error = "types is not a set of known types";
                return false;
            }

            typeFlags = (RecipeTypes)number;
        }

        var seasonFlags = RecipeSeasons.None;
        if (!string.IsNullOrEmpty(seasons))
        {
            if (!int.TryParse(seasons, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                || number == 0 || ((RecipeSeasons)number & ~RecipeSeasonOrder.Defined) != 0)
            {
                error = "seasons is not a set of known seasons";
                return false;
            }

            seasonFlags = (RecipeSeasons)number;
        }

        if (!TryParseMinutes(ready, "ready", out var readyMax, out error)
            || !TryParseMinutes(readyMin, "readymin", out var readyMinimum, out error))
        {
            return false;
        }

        if (readyMinimum > readyMax)
        {
            error = "readymin is more than ready";
            return false;
        }

        if (!TryParseIds(with, out var withIds, out error, "with") || !TryParseIds(without, out var withoutIds, out error, "without"))
            return false;

        if (!string.IsNullOrEmpty(fits) && fits is not ("0" or "1"))
        {
            error = "fits is not 0 or 1";
            return false;
        }

        var picked = RecipeStatus.Any;
        if (!string.IsNullOrEmpty(status))
        {
            if (status == "draft")
            {
                picked = RecipeStatus.Draft;
            }
            else if (status == "published")
            {
                picked = RecipeStatus.Published;
            }
            else
            {
                error = "status is not draft or published";
                return false;
            }
        }

        query = new RecipeQuery(text, mine, cook, typeFlags, readyMax, withIds, withoutIds, fits == "1", readyMinimum, scope, picked, seasonFlags);
        return true;
    }

    /// <summary>Returns the query string for the API, with its leading <c>?</c>, or an empty string for an empty query.</summary>
    public string ToQueryString()
    {
        var parts = new List<string>(6);
        if (Text.Length > 0)
        {
            parts.Add("q=" + Uri.EscapeDataString(Text));
        }
        if (Mine)
        {
            parts.Add("by=mine");
        }
        else if (CookId is { } cook)
        {
            parts.Add("by=" + cook.ToString(CultureInfo.InvariantCulture));
        }
        else if (Scope == RecipeScope.Home)
        {
            parts.Add("by=home");
        }
        else if (Scope == RecipeScope.Others)
        {
            parts.Add("by=others");
        }
        if (Types != RecipeTypes.None)
        {
            parts.Add("types=" + ((int)Types).ToString(CultureInfo.InvariantCulture));
        }
        if (Seasons != RecipeSeasons.None)
        {
            parts.Add("seasons=" + ((int)Seasons).ToString(CultureInfo.InvariantCulture));
        }
        if (ReadyMax is { } minutes)
        {
            parts.Add("ready=" + minutes.ToString(CultureInfo.InvariantCulture));
        }
        if (ReadyMin is { } shortest)
        {
            parts.Add("readymin=" + shortest.ToString(CultureInfo.InvariantCulture));
        }
        if (With.Count > 0)
        {
            parts.Add("with=" + Ids(With));
        }
        if (Without.Count > 0)
        {
            parts.Add("without=" + Ids(Without));
        }
        if (Fits)
        {
            parts.Add("fits=1");
        }
        if (Status != RecipeStatus.Any)
        {
            parts.Add(Status == RecipeStatus.Draft ? "status=draft" : "status=published");
        }
        return parts.Count == 0 ? "" : "?" + string.Join('&', parts);
    }

    // A word starts at a letter or digit and goes on through letters, digits and combining marks (the
    // vowel signs of other scripts). It works on runes, so a letter outside the basic range is one letter.
    private static List<string> SplitWords(string text)
    {
        var words = new List<string>();
        var start = -1;
        var index = 0;
        foreach (var rune in text.EnumerateRunes())
        {
            if (Rune.IsLetterOrDigit(rune) || (start >= 0 && IsMark(rune)))
            {
                if (start < 0)
                {
                    start = index;
                }
            }
            else if (start >= 0)
            {
                words.Add(text[start..index]);
                start = -1;
            }

            index += rune.Utf16SequenceLength;
        }

        if (start >= 0)
        {
            words.Add(text[start..]);
        }
        return words;
    }

    // The vowel signs and accents of a script. Not the variation selectors (U+FE00 to U+FE0F) that make a
    // letter or digit into an emoji, nor an enclosing mark such as the keycap: they end a word like any
    // other emoji part.
    private static bool IsMark(Rune rune) =>
        Rune.GetUnicodeCategory(rune) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark
        && rune.Value is not (>= 0xFE00 and <= 0xFE0F);

    private static string Ids(IReadOnlyList<int> ids) =>
        string.Join(',', ids.Select(id => id.ToString(CultureInfo.InvariantCulture)));

    private static bool TryParseId(string text, out int id) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;

    private static bool TryParseMinutes(string? text, string name, out int? minutes, out string? error)
    {
        minutes = null;
        error = null;
        if (string.IsNullOrEmpty(text))
            return true;

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number is < 1 or > RecipeRules.ReadyInMax)
        {
            error = name + " is not a number of minutes from 1 to " + RecipeRules.ReadyInMax.ToString(CultureInfo.InvariantCulture);
            return false;
        }

        minutes = number;
        return true;
    }

    private static bool TryParseIds(string? text, out IReadOnlyList<int> ids, out string? error, string name)
    {
        ids = [];
        error = null;
        if (string.IsNullOrEmpty(text))
            return true;

        var parsed = new List<int>();
        foreach (var part in text.Split(','))
        {
            if (!TryParseId(part, out var id))
            {
                error = name + " is not a list of ingredient ids";
                return false;
            }

            if (!parsed.Contains(id))
            {
                parsed.Add(id);
            }
        }

        if (parsed.Count > IngredientsMax)
        {
            error = name + " has more than " + IngredientsMax.ToString(CultureInfo.InvariantCulture) + " ingredients";
            return false;
        }

        ids = parsed;
        return true;
    }
}

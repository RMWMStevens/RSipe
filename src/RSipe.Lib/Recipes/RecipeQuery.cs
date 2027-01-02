using System.Globalization;
using System.Text;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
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
/// <param name="Fits">Leave out the recipes that break the caller's food rules (<see cref="RecipeSummary.BreaksRules"/>) and fit with neither swaps (<see cref="RecipeSummary.FitsWithSwaps"/>) nor the variation that opens (<see cref="RecipeSummary.FitsWithVariation"/>).</param>
/// <param name="ReadyMin">A recipe matches when it is ready in at least this many minutes. A recipe without a ready-in time never matches a ready-in limit.</param>
/// <param name="Scope">Which recipes the query starts from: every visible one, the start screen's (<see cref="RecipeScope.Home"/>) or those of members outside the caller's groups (<see cref="RecipeScope.Others"/>). Not a filter: it is not counted.</param>
/// <param name="Status">Only drafts or only published recipes (<see cref="RecipeStatus"/>).</param>
/// <param name="Seasons">A recipe matches when it has any of these seasons; none means no season filter.</param>
/// <param name="SpiceMax">A recipe matches when its spice level is this one or lower; <see cref="RecipeSpice.None"/> means no spice filter, and a recipe without a level never matches.</param>
/// <param name="Style">A recipe matches when its style is this one; <see cref="RecipeStyle.None"/> means no style filter, and a recipe without a style never matches.</param>
/// <param name="RatingMin">A recipe matches when the average the card shows is at least this many stars; null means no rating filter, and a recipe without ratings never matches.</param>
/// <param name="Sources">A recipe matches when its source is one of these; null or empty means no source filter.</param>
/// <param name="Diet">Vegan, vegetarian or pescatarian (<see cref="DietLevel.Fish"/>): a recipe matches when it keeps to it as written, with swaps or with a variation (<see cref="RecipeSummary.FilterFit"/>); null means no diet filter.</param>
/// <param name="WithoutAllergens">A recipe matches when it keeps none of these allergens, as written, with swaps or with a variation. A recipe never matches when the version that would match has an ingredient whose diet or allergens the filter needs and are not known.</param>
/// <param name="LastCooked">A recipe matches when nobody eating had it in the last 4 weeks, or never (<see cref="Recipes.LastCooked"/>).</param>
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
    RecipeSeasons Seasons = RecipeSeasons.None,
    RecipeSpice SpiceMax = RecipeSpice.None,
    RecipeStyle Style = RecipeStyle.None,
    int? RatingMin = null,
    IReadOnlyList<SourceKind>? Sources = null,
    DietLevel? Diet = null,
    Allergens WithoutAllergens = Allergens.None,
    LastCooked LastCooked = LastCooked.Any)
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
            var all = WordSplit.SplitWords(TextNormalizer.Normalize(Text));
            return all.Sum(word => word.EnumerateRunes().Count(Rune.IsLetterOrDigit)) < TextMin
                ? []
                : all.Distinct(StringComparer.Ordinal).Take(WordsMax).ToArray();
        }
    }

    /// <summary>True when the Diet or the Without allergens filter is on.</summary>
    public bool HasDietFilters => Diet is not null || WithoutAllergens != Allergens.None;

    /// <summary>The number of filters that are on, as the chips show them: the ready-in range is one, each picked source and allergen is one. The search text is not a filter.</summary>
    public int FilterCount =>
        (Mine || CookId is not null ? 1 : 0)
        + RecipeTypeOrder.Split(Types).Count()
        + RecipeSeasonOrder.Split(Seasons).Count()
        + (ReadyMax is null && ReadyMin is null ? 0 : 1)
        + With.Count
        + Without.Count
        + (Fits ? 1 : 0)
        + (Status == RecipeStatus.Any ? 0 : 1)
        + (SpiceMax == RecipeSpice.None ? 0 : 1)
        + (Style == RecipeStyle.None ? 0 : 1)
        + (RatingMin is null ? 0 : 1)
        + (Sources?.Count ?? 0)
        + (Diet is null ? 0 : 1)
        + FoodRulesRules.SingleAllergens.Count(allergen => WithoutAllergens.HasFlag(allergen))
        + (LastCooked == LastCooked.Any ? 0 : 1);

    /// <summary>The filters that stay open in the wide sidebar: each type, the ready-in range and the diet.</summary>
    public int SidebarFilterCount =>
        RecipeTypeOrder.Split(Types).Count()
        + (ReadyMax is null && ReadyMin is null ? 0 : 1)
        + (Diet is null ? 0 : 1);

    /// <summary>The filters that remain behind More filters on a wide screen, as its badge counts them.</summary>
    public int MoreFilterCount => FilterCount - SidebarFilterCount;

    /// <summary>True when the query changes the list: a search text with at least <see cref="TextMin"/> letters and digits, or any filter.</summary>
    public bool IsActive => Words.Count > 0 || FilterCount > 0;

    /// <summary>
    /// Reads the query-string values of <c>GET /api/v1/recipes</c>: <paramref name="by"/> is
    /// <c>mine</c>, <c>home</c>, <c>others</c> or a member id, the lists are ids and types are the flags as one number; <paramref name="fits"/>
    /// is <c>1</c> (or <c>0</c>, which is the same as none); <paramref name="ready"/> is the longest and
    /// <paramref name="readyMin"/> the shortest ready-in time, and the shortest is not more than the longest.
    /// Returns false, with a short reason, for a value that is too long, too many, out of range or malformed.
    /// The same for a <paramref name="status"/> other than <c>draft</c> or <c>published</c>.
    /// <paramref name="seasons"/> are flags as one number, like the types. <paramref name="spice"/> is the highest level
    /// that still matches, <paramref name="style"/> the one style, <paramref name="rating"/> the least stars (3 or 4) and
    /// <paramref name="source"/> a list of source numbers, like the ingredient lists. <paramref name="diet"/> is one
    /// <see cref="DietLevel"/> from 1 to 3 and <paramref name="allergens"/> allergen flags as one number.
    /// <paramref name="cooked"/> is one <see cref="Recipes.LastCooked"/> pick, 1 or 2.
    /// </summary>
    public static bool TryParse(
        string? text, string? by, string? types, string? ready, string? with, string? without, string? fits, string? readyMin,
        string? status, string? seasons, string? spice, string? style, string? rating, string? source, string? diet, string? allergens, string? cooked,
        out RecipeQuery query, out string? error)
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

        if (!TryParseFlags(types, "types", (int)RecipeTypeOrder.Defined, out var typeFlags, out error)
            || !TryParseFlags(seasons, "seasons", (int)RecipeSeasonOrder.Defined, out var seasonFlags, out error))
        {
            return false;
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

        if (!TryParseLevel(spice, "spice", RecipeSpice.NotSpicy, RecipeSpice.Hot, out var spiceMax, out error)
            || !TryParseLevel(style, "style", RecipeStyle.Easy, RecipeStyle.Fancy, out var stylePick, out error)
            || !TryParseRating(rating, out var ratingMin, out error)
            || !TryParseSources(source, out var sources, out error)
            || !TryParseLevel(diet, "diet", DietLevel.Vegan, DietLevel.Fish, out var dietPick, out error)
            || !TryParseFlags(allergens, "allergens", (int)FoodRulesRules.AllAllergens, out var allergenFlags, out error)
            || !TryParseLevel(cooked, "cooked", LastCooked.NotInFourWeeks, LastCooked.Never, out var cookedPick, out error))
        {
            return false;
        }

        query = new RecipeQuery(text, mine, cook, (RecipeTypes)typeFlags, readyMax, withIds, withoutIds, fits == "1", readyMinimum, scope, picked,
            (RecipeSeasons)seasonFlags, spiceMax, stylePick, ratingMin, sources, dietPick == default ? null : dietPick, (Allergens)allergenFlags, cookedPick);
        return true;
    }

    // Flags as one number, only bits of "defined"; empty means no filter (0).
    private static bool TryParseFlags(string? text, string name, int defined, out int flags, out string? error)
    {
        flags = 0;
        error = null;
        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
            || number == 0 || (number & ~defined) != 0)
        {
            error = $"{name} is not a set of known {name}";
            return false;
        }

        flags = number;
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
        if (SpiceMax != RecipeSpice.None)
        {
            parts.Add("spice=" + ((int)SpiceMax).ToString(CultureInfo.InvariantCulture));
        }
        if (Style != RecipeStyle.None)
        {
            parts.Add("style=" + ((int)Style).ToString(CultureInfo.InvariantCulture));
        }
        if (RatingMin is { } stars)
        {
            parts.Add("rating=" + stars.ToString(CultureInfo.InvariantCulture));
        }
        if (Sources is { Count: > 0 } sources)
        {
            parts.Add("source=" + string.Join(',', sources.Select(source => ((int)source).ToString(CultureInfo.InvariantCulture))));
        }
        if (Diet is { } diet)
        {
            parts.Add("diet=" + ((int)diet).ToString(CultureInfo.InvariantCulture));
        }
        if (WithoutAllergens != Allergens.None)
        {
            parts.Add("allergens=" + ((int)WithoutAllergens).ToString(CultureInfo.InvariantCulture));
        }
        if (LastCooked != LastCooked.Any)
        {
            parts.Add("cooked=" + ((int)LastCooked).ToString(CultureInfo.InvariantCulture));
        }
        return parts.Count == 0 ? "" : "?" + string.Join('&', parts);
    }

    private static string Ids(IReadOnlyList<int> ids) =>
        string.Join(',', ids.Select(id => id.ToString(CultureInfo.InvariantCulture)));

    private static bool TryParseId(string text, out int id) =>
        int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out id) && id > 0;

    // A single pick as its number, from the lowest to the highest value that counts; empty means no filter.
    private static bool TryParseLevel<T>(string? text, string name, T lowest, T highest, out T value, out string? error)
        where T : struct, Enum
    {
        value = default;
        error = null;
        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        var min = Convert.ToInt32(lowest, CultureInfo.InvariantCulture);
        var max = Convert.ToInt32(highest, CultureInfo.InvariantCulture);
        if (!int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out var number) || number < min || number > max)
        {
            error = name + " is not a number from " + min.ToString(CultureInfo.InvariantCulture) + " to " + max.ToString(CultureInfo.InvariantCulture);
            return false;
        }

        value = (T)Enum.ToObject(typeof(T), number);
        return true;
    }

    // The least stars of the rating filter: 3 or 4, the picks the sheet offers.
    private static bool TryParseRating(string? text, out int? rating, out string? error)
    {
        rating = null;
        error = null;
        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        if (text is not ("3" or "4"))
        {
            error = "rating is not 3 or 4";
            return false;
        }

        rating = text == "3" ? 3 : 4;
        return true;
    }

    // The picked sources as their numbers, each once. A recipe is never Copied: a copy keeps the original's source.
    private static bool TryParseSources(string? text, out IReadOnlyList<SourceKind> sources, out string? error)
    {
        sources = [];
        error = null;
        if (string.IsNullOrEmpty(text))
        {
            return true;
        }

        var picked = new List<SourceKind>();
        foreach (var part in text.Split(','))
        {
            if (!int.TryParse(part, NumberStyles.None, CultureInfo.InvariantCulture, out var number)
                || number < (int)SourceKind.Own || number > (int)SourceKind.Product)
            {
                error = "source is not a list of known sources";
                return false;
            }

            var kind = (SourceKind)number;
            if (!picked.Contains(kind))
            {
                picked.Add(kind);
            }
        }

        sources = picked;
        return true;
    }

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

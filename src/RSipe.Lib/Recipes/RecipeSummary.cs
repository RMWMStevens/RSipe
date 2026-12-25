using System.Text.Json.Serialization;

namespace RSipe.Lib.Recipes;

/// <summary>A recipe as the list shows it.</summary>
/// <param name="AuthorName">Empty for a member who left: the app shows "former member".</param>
/// <param name="BreaksRules">
/// True when a line of the recipe, as written, breaks the caller's food rules, or the recipe is spicier than the lowest
/// spice limit of the people eating. Always false for a caller with
/// none. It is not in the copy of the list kept on the device (<see cref="RecipeListText"/>): food rules stay in memory.
/// </param>
/// <param name="PhotoName">The name of the photo the card shows (the box photo of a product recipe, else the dish photo), or null.</param>
/// <param name="ListedAt">When the recipe was published, or created for a draft: the date "Newest" and "Oldest" order by. UTC.</param>
/// <param name="Views">The views of the recipe by all members in the last 12 months (one per member per day). Older views are only in the recipe's total, which the list does not send.</param>
/// <param name="LastOpenedAt">When the caller last opened the recipe page, or null when not in the last 12 months (once the view sweep has run: until then an older opening still counts). UTC.</param>
/// <param name="PinnedAt">When the caller pinned the recipe, or null when it is not pinned. UTC.</param>
/// <param name="Language">The language the recipe is written in (<c>nl</c> or <c>en</c>), or null when it is not known or is neither.</param>
/// <param name="TranslatedName">The name in the other language, made by machine, or null.</param>
/// <param name="Version">The recipe's version on the server: it grows with each save. It tells the device whether its offline copy is old. It is not in the copy of the list kept on the device (<see cref="RecipeListText"/>): 0 there.</param>
/// <param name="ContentStamp">Grows with each photo change, contributed variation change and saved translation correction, which leave <paramref name="Version"/> alone. With the version it tells the device whether its offline copy is old. 0 in the copy of the list kept on the device, as the version is.</param>
/// <param name="DishPhotoName">The name of the recipe page's photo (the dish photo), or null. It can differ from <paramref name="PhotoName"/>, which is the box photo for a product recipe.</param>
/// <param name="DishPhotoWidth">The dish photo's width in pixels, 0 with no dish photo. With the height it gives the recipe page the photo's place before the recipe has loaded.</param>
/// <param name="DishPhotoHeight">The dish photo's height in pixels, 0 with no dish photo.</param>
/// <param name="FitsWithSwaps">
/// True when <paramref name="BreaksRules"/> is true, the recipe page opens no variation for the rules, and every line
/// that breaks them has a fitting catalogue swap (<c>docs/features/swaps.md</c>). Not in the copy of the list kept on
/// the device, like <paramref name="BreaksRules"/>.
/// </param>
/// <param name="Dislikes">
/// How many of the people eating (the caller included) don't like an ingredient of the recipe as written. The
/// "Suggested" order sorts on it. Not in the copy of the list kept on the device, like <paramref name="BreaksRules"/>.
/// </param>
/// <param name="Seasons">The seasons and special days the recipe fits; the cards do not show them.</param>
/// <param name="RatingAverage">
/// The average of the Would make again stars over all members, with one decimal, or null when the recipe has no
/// ratings. The cards show it and the "Best rated" order sorts on it. It is in the copy of the list kept on the
/// device too, so the order works offline.
/// </param>
/// <param name="RatingCount">The number of ratings over all members. It breaks the tie of <see cref="RatingAverage"/> in the "Best rated" order.</param>
/// <param name="NotesStamp">
/// <see cref="PersonalNoteRules.Stamp(IEnumerable{PersonalNote})"/> of the notes the caller reads on the recipe. Not in the copy of the list
/// kept on the device, like <paramref name="Version"/>.
/// </param>
/// <param name="LastDayEaten">
/// The last day someone eating (the caller included, as the <c>eating</c> pick gives them) has this recipe cooked,
/// over the rows of the people eating in the last 12 months, or null when nobody eating has. One day for all the people eating
/// together. The "Suggested" order sorts on it. Not in the copy of the list kept on the device, like
/// <paramref name="BreaksRules"/>: what someone ate stays on the server.
/// </param>
/// <param name="Style">The author's pick of how much work the recipe is; the cards do not show it. It is in the copy of the list kept on the device, so the style filter works offline.</param>
/// <param name="Spice">The author's pick of how spicy the recipe is; the cards do not show it. It is in the copy of the list kept on the device, so the spice filter works offline.</param>
/// <param name="SourceKind">Where the recipe comes from. It is in the copy of the list kept on the device, so the source filter works offline.</param>
/// <param name="FitsWithVariation">
/// True when <paramref name="BreaksRules"/> is true, the recipe page opens a variation for the rules
/// (<see cref="Food.FitVariation"/>), and that variation has no line to leave out that no swap fits. Not in the copy of
/// the list kept on the device, like <paramref name="BreaksRules"/>.
/// </param>
/// <param name="OnlyTooSpicy">
/// True when <paramref name="BreaksRules"/> is true and the spice limit is the only reason left: nothing else breaks
/// the rules, or swaps or a variation solve it. Not in the copy of the list kept on the device, like <paramref name="BreaksRules"/>.
/// </param>
/// <param name="FilterFit">
/// What the recipe needs to keep to the query's Diet and Without allergens filters: nothing, swaps or a variation. It
/// is about the filters only, not the food rules. Not in the copy of the list kept on the device.
/// </param>
public sealed record RecipeSummary(
    int Id,
    string Name,
    RecipeTypes Types,
    int? ReadyInMinutes,
    string? AuthorName,
    bool IsDraft,
    bool IsMine,
    bool BreaksRules = false,
    string? PhotoName = null,
    DateTime ListedAt = default,
    int Views = 0,
    DateTime? LastOpenedAt = null,
    DateTime? PinnedAt = null,
    string? Language = null,
    string? TranslatedName = null,
    int Version = 0,
    int ContentStamp = 0,
    string? DishPhotoName = null,
    int DishPhotoWidth = 0,
    int DishPhotoHeight = 0,
    bool FitsWithSwaps = false,
    int Dislikes = 0,
    RecipeSeasons Seasons = RecipeSeasons.None,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] double? RatingAverage = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] int RatingCount = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] long NotesStamp = 0,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] DateOnly? LastDayEaten = null,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] RecipeStyle Style = RecipeStyle.None,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] RecipeSpice Spice = RecipeSpice.None,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] SourceKind SourceKind = SourceKind.Own,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool FitsWithVariation = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] bool OnlyTooSpicy = false,
    [property: JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)] RecipeFilterFit FilterFit = RecipeFilterFit.None)
{
    /// <summary>
    /// Returns the name a reader in <paramref name="language"/> (<c>nl</c> or <c>en</c>) sees: the machine translation of the name
    /// when the recipe is written in the other language and has one, else the name.
    /// </summary>
    public string NameIn(string language) => NameFor(Name, Language, TranslatedName, language);

    // The rule of NameIn, for another record that carries a recipe's names.
    internal static string NameFor(string name, string? written, string? translated, string language) =>
        translated is not null && written is not null && written != language ? translated : name;

    /// <summary>
    /// The one "fits" mark of the card: the most it takes to fit, for the food rules or for the Diet and Without
    /// allergens filters (a variation over swaps), or <see cref="RecipeFilterFit.None"/> for no such mark.
    /// </summary>
    [JsonIgnore]
    public RecipeFilterFit FitMark =>
        FitsWithVariation || FilterFit == RecipeFilterFit.Variation ? RecipeFilterFit.Variation
        : FitsWithSwaps || FilterFit == RecipeFilterFit.Swaps ? RecipeFilterFit.Swaps
        : RecipeFilterFit.None;

    /// <summary>
    /// True when the card warns that the recipe breaks the food rules: it does, and neither swaps nor a variation fix it
    /// for the rules. The warning and <see cref="FitMark"/> both show when only the filters fit.
    /// </summary>
    [JsonIgnore]
    public bool WarnsOfRules => BreaksRules && !FitsWithSwaps && !FitsWithVariation;

    /// <summary>True when the caller pinned the recipe. Not in the JSON: <see cref="PinnedAt"/> says it.</summary>
    [JsonIgnore]
    public bool IsPinned => PinnedAt is not null;
}

using RSipe.Lib.Ingredients;
using RSipe.Lib.Photos;

namespace RSipe.Lib.Recipes;

/// <summary>
/// A whole recipe. <see cref="Version"/> goes back with the next save, to catch a stale save.
/// <see cref="ContributedVariations"/> are the variations of other members that the caller may see: best rated first in the answer of the read call, oldest first in every other answer.
/// <see cref="IsPinned"/> is true only in the answer of the read call, when the caller pinned the recipe.
/// <see cref="IsAdded"/> is true only in the answer of the read call, for a recipe of another member that is in the caller's own recipes.
/// <see cref="ReplacedIngredients"/> holds the notes the caller has not closed yet, about an ingredient the admin swapped out of this recipe, and only the read call fills it.
/// <see cref="Language"/> is the language the author wrote it in, <c>nl</c> or <c>en</c>; empty for a recipe saved before the field existed.
/// <see cref="Translated"/> is set only in the answer of the read call and on the share page, and only for a published recipe.
/// <see cref="ContentStamp"/> grows with each photo change, contributed variation change and saved translation correction, which leave <see cref="Version"/> alone.
/// <see cref="SourceBarcode"/> is the stored barcode of a product recipe's box, or <see langword="null"/>.
/// <see cref="BasedOn"/> is set for a copy of another member's recipe.
/// <see cref="Notes"/> holds the personal notes the caller reads on a published recipe, their own first, and only the read call fills it.
/// <see cref="Ratings"/> holds the ratings the caller reads on a published recipe, and only the read call fills it; it is null for a draft and when there are none.
/// <see cref="Style"/> and <see cref="Spice"/> are the author's picks; <see cref="RecipeStyle.None"/> and <see cref="RecipeSpice.None"/> mean not picked.
/// </summary>
public sealed record RecipeDetails(
    int Id,
    string Name,
    string? Description,
    RecipeTypes Types,
    int YieldAmount,
    YieldUnit YieldUnit,
    int? ReadyInMinutes,
    StepLayout StepLayout,
    SourceKind SourceKind,
    string? SourceName,
    string? SourceBrand,
    string? SourceLink,
    bool IsDraft,
    bool IsMine,
    string? AuthorName,
    int Version,
    IReadOnlyList<RecipeIngredientLine> Ingredients,
    IReadOnlyList<RecipeStep> Steps,
    IReadOnlyList<RecipeVariation> Variations,
    IReadOnlyList<ContributedVariation> ContributedVariations,
    PhotoInfo? DishPhoto = null,
    PhotoInfo? BoxPhoto = null,
    bool IsPinned = false,
    string? Language = null,
    RecipeTranslated? Translated = null,
    int ContentStamp = 0,
    string? SourceBarcode = null,
    bool IsAdded = false,
    IReadOnlyList<IngredientReplaced>? ReplacedIngredients = null,
    RecipeSeasons Seasons = RecipeSeasons.None,
    RecipeBasedOn? BasedOn = null,
    IReadOnlyList<PersonalNote>? Notes = null,
    RecipeRatingsView? Ratings = null,
    RecipeStyle Style = RecipeStyle.None,
    RecipeSpice Spice = RecipeSpice.None)
{
    /// <summary>
    /// Returns the recipe as a reader in <paramref name="language"/> (<c>nl</c> or <c>en</c>) reads it: the translated copy, or the
    /// recipe itself when nothing is translated into that language.
    /// </summary>
    public RecipeDetails In(string language) => (language == RecipeLanguages.Dutch ? Translated?.Dutch : Translated?.English) ?? this;

    /// <summary>True when a reader in <paramref name="language"/> gets a translated copy.</summary>
    public bool IsTranslatedFor(string language) => !ReferenceEquals(In(language), this);

    /// <summary>The members who corrected a text that reads in <paramref name="language"/>, newest first; null for a member who left.</summary>
    public string?[] ImprovedBy(string language) =>
        language == RecipeLanguages.Dutch ? Translated?.DutchImprovedBy ?? [] : Translated?.EnglishImprovedBy ?? [];

    // A release that does not know variations sends no such list, and a client that is still open (it runs the old
    // version until an update applies: docs/features/app-updates.md) reads it as an empty one.
    public IReadOnlyList<RecipeVariation> Variations { get; init; } = Variations ?? [];

    public IReadOnlyList<ContributedVariation> ContributedVariations { get; init; } = ContributedVariations ?? [];
}

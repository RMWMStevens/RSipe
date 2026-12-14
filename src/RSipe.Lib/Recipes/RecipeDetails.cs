using RSipe.Lib.Photos;

namespace RSipe.Lib.Recipes;

/// <summary>
/// A whole recipe. <see cref="Version"/> goes back with the next save, to catch a stale save.
/// <see cref="ContributedVariations"/> are the variations of other members that the caller may see, oldest first.
/// <see cref="IsPinned"/> is true only in the answer of the read call, when the caller pinned the recipe.
/// <see cref="Language"/> is the language the author wrote it in, <c>nl</c> or <c>en</c>; empty for a recipe saved before the field existed.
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
    string? Language = null)
{
    // A release that does not know variations sends no such list, and a client that is still open (it updates only
    // when the member taps the banner) reads it as an empty one.
    public IReadOnlyList<RecipeVariation> Variations { get; init; } = Variations ?? [];

    public IReadOnlyList<ContributedVariation> ContributedVariations { get; init; } = ContributedVariations ?? [];
}

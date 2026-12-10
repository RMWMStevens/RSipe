namespace RSipe.Lib.Recipes;

/// <summary>
/// A whole recipe. <see cref="Version"/> goes back with the next save, to catch a stale save.
/// <see cref="ContributedVariations"/> are the variations of other members that the caller may see, oldest first.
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
    IReadOnlyList<ContributedVariation> ContributedVariations);

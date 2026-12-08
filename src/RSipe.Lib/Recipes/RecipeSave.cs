namespace RSipe.Lib.Recipes;

/// <summary>
/// The body of a create or a save: the whole recipe. <see cref="Version"/> is the version the editor
/// started from; a create ignores it.
/// </summary>
public sealed record RecipeSave(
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
    int Version,
    IReadOnlyList<RecipeIngredientSave> Ingredients,
    IReadOnlyList<RecipeStep> Steps);

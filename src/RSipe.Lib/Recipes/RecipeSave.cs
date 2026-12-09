namespace RSipe.Lib.Recipes;

/// <summary>
/// The body of a create or a save: the whole recipe. <see cref="Version"/> is the version the editor
/// started from; a create ignores it. <see cref="Variations"/> is the recipe's whole list of variations,
/// in the author's order. A save of a recipe that has variations must send it: without it (a client from
/// before variations existed) the server refuses the save, so it can't drop them.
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
    IReadOnlyList<RecipeStep> Steps,
    IReadOnlyList<RecipeVariationSave>? Variations = null);

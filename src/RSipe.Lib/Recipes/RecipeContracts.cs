namespace RSipe.Lib.Recipes;

/// <summary>The paths of the recipe API, for the server and the client.</summary>
public static class RecipePaths
{
    public const string Recipes = "/api/v1/recipes";
    public const string Ingredients = "/api/v1/ingredients";

    public static string Recipe(int id) => $"{Recipes}/{id}";

    public static string Publish(int id) => $"{Recipes}/{id}/publish";
}

/// <summary>A recipe as the list shows it.</summary>
/// <param name="AuthorName">Empty for a member who left: the app shows "former member".</param>
public sealed record RecipeSummary(
    int Id,
    string Name,
    RecipeTypes Types,
    int? ReadyInMinutes,
    string? AuthorName,
    bool IsDraft,
    bool IsMine);

/// <summary>An ingredient of the catalogue, with its names in both languages.</summary>
public sealed record IngredientName(int Id, string? NameNl, string? PluralNl, string? NameEn, string? PluralEn);

/// <summary>A step of a recipe.</summary>
public sealed record RecipeStep(string Text, int? DurationMinutes, bool IsPrep);

/// <summary>An ingredient line of a recipe, as the recipe page shows it.</summary>
public sealed record RecipeIngredientLine(
    decimal? Amount,
    Unit Unit,
    IngredientName Ingredient,
    string? Section,
    string? Note,
    bool DontScale);

/// <summary>A whole recipe. <see cref="Version"/> goes back with the next save, to catch a stale save.</summary>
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
    IReadOnlyList<RecipeStep> Steps);

/// <summary>
/// An ingredient line in a save: a catalogue ingredient by <see cref="IngredientId"/>, or a new one by
/// <see cref="NewIngredientName"/> in <see cref="NewIngredientLanguage"/> ("nl" or "en"). The server
/// reuses a catalogue ingredient with the same normalized name in either language.
/// </summary>
public sealed record RecipeIngredientSave(
    decimal? Amount,
    Unit Unit,
    int? IngredientId,
    string? NewIngredientName,
    string? NewIngredientLanguage,
    string? Section,
    string? Note,
    bool DontScale);

/// <summary>
/// The part of a 400 answer the client reads: for each field, the names of the rules it breaks,
/// such as <c>{"name": ["Required"]}</c>.
/// </summary>
public sealed record ValidationProblemBody(Dictionary<string, string[]>? Errors);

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

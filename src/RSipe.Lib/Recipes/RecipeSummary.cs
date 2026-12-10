namespace RSipe.Lib.Recipes;

/// <summary>A recipe as the list shows it.</summary>
/// <param name="AuthorName">Empty for a member who left: the app shows "former member".</param>
/// <param name="BreaksRules">
/// True when a line of the recipe, as written, breaks the caller's food rules. Always false for a caller with
/// none. It is not in the copy of the list kept on the device (<see cref="RecipeListText"/>): food rules stay in memory.
/// </param>
public sealed record RecipeSummary(
    int Id,
    string Name,
    RecipeTypes Types,
    int? ReadyInMinutes,
    string? AuthorName,
    bool IsDraft,
    bool IsMine,
    bool BreaksRules = false);

namespace RSipe.Lib.Recipes;

/// <summary>A recipe as the list shows it.</summary>
/// <param name="AuthorName">Empty for a member who left: the app shows "former member".</param>
/// <param name="PhotoName">The name of the photo the card shows (the box photo of a product recipe, else the dish photo), or empty.</param>
public sealed record RecipeSummary(
    int Id,
    string Name,
    RecipeTypes Types,
    int? ReadyInMinutes,
    string? AuthorName,
    bool IsDraft,
    bool IsMine,
    string? PhotoName = null);

using System.Text.Json.Serialization;

namespace RSipe.Lib.Recipes;

/// <summary>A recipe as the list shows it.</summary>
/// <param name="AuthorName">Empty for a member who left: the app shows "former member".</param>
/// <param name="BreaksRules">
/// True when a line of the recipe, as written, breaks the caller's food rules. Always false for a caller with
/// none. It is not in the copy of the list kept on the device (<see cref="RecipeListText"/>): food rules stay in memory.
/// </param>
/// <param name="PhotoName">The name of the photo the card shows (the box photo of a product recipe, else the dish photo), or null.</param>
/// <param name="ListedAt">When the recipe was published, or created for a draft: the date "Newest" and "Oldest" order by. UTC.</param>
/// <param name="Views">The views of the recipe by all members, all time (one per member per day).</param>
/// <param name="LastOpenedAt">When the caller last opened the recipe page, or null when never. UTC.</param>
/// <param name="PinnedAt">When the caller pinned the recipe, or null when it is not pinned. UTC.</param>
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
    DateTime? PinnedAt = null)
{
    /// <summary>True when the caller pinned the recipe. Not in the JSON: <see cref="PinnedAt"/> says it.</summary>
    [JsonIgnore]
    public bool IsPinned => PinnedAt is not null;
}

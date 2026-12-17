namespace RSipe.DAL.Entities;

/// <summary>
/// A recipe of someone else that a member keeps among their own recipes: it shows in the list on their start screen
/// with its cook's name. Only the member sees their adds. A member adds a recipe at most once. The database deletes
/// an add with its recipe and its member; the member's row stays when they leave, so leaving deletes the adds by hand.
/// </summary>
public sealed class RecipeAdd
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public int UserId { get; set; }

    public DateTime AddedAt { get; set; }
}

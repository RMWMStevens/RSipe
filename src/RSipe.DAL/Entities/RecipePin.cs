namespace RSipe.DAL.Entities;

/// <summary>
/// A recipe a member pinned: it shows in the "Pinned" row at the top of their start screen. Only the member sees their
/// pins. A member pins a recipe at most once. The database deletes a pin with its recipe and its member; the
/// member's row stays when they leave, so leaving deletes the pins by hand.
/// </summary>
public sealed class RecipePin
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public int UserId { get; set; }

    public DateTime PinnedAt { get; set; }
}

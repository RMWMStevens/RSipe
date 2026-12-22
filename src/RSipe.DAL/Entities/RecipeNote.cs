namespace RSipe.DAL.Entities;

/// <summary>
/// A member's note on a published recipe: at most one per member and recipe. The member reads it, and with
/// <see cref="ForGroups"/> the members of their groups too. The database deletes a note with its recipe and its member.
/// The member's row stays when they leave, so leaving deletes the notes by hand.
/// </summary>
public sealed class RecipeNote
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public int UserId { get; set; }

    public string Text { get; set; } = "";

    public bool ForGroups { get; set; }

    public DateTime UpdatedAt { get; set; }
}

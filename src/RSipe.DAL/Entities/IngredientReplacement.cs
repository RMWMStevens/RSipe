namespace RSipe.DAL.Entities;

/// <summary>
/// A note to a member about an ingredient the admin swapped out of their recipe, or out of their contributed variation of
/// it. The member sees it once on the recipe, and closing it deletes the row. The names are text, because the old ingredient
/// is gone. The database deletes a note with its recipe, its member and its variation; the member's row stays when they
/// leave, so leaving deletes the notes by hand.
/// </summary>
public sealed class IngredientReplacement
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public int UserId { get; set; }

    /// <summary>The contributed variation the note is about, or <see langword="null"/> for the recipe itself.</summary>
    public int? ContributionId { get; set; }

    /// <summary>The name of the old ingredient, in the recipe's language.</summary>
    public string Was { get; set; } = "";

    /// <summary>The name of the ingredient that took its place, in the recipe's language.</summary>
    public string Now { get; set; } = "";

    public DateTime CreatedAt { get; set; }
}

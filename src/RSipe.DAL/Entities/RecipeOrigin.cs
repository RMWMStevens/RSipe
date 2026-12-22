namespace RSipe.DAL.Entities;

/// <summary>
/// The recipe a copy was made from, for the copy's "Based on" line. Written when the copy is created, and a member can't change
/// or remove it. The database deletes it with the copy. The original and its author have no foreign key: the original can be
/// deleted and the line stays, and leaving keeps the member's row.
/// </summary>
public sealed class RecipeOrigin
{
    /// <summary>The copy. One row per copy.</summary>
    public int RecipeId { get; set; }

    public Recipe Recipe { get; set; } = null!;

    /// <summary>The original. Recipe ids are never used again, so a deleted one finds no other recipe.</summary>
    public int OriginalId { get; set; }

    /// <summary>The original's name when the copy was made, and its last name once it is deleted.</summary>
    public required string Name { get; set; }

    /// <summary>The language of <see cref="Name"/>, or <see langword="null"/> for a recipe without one.</summary>
    public string? Language { get; set; }

    public int AuthorId { get; set; }
}

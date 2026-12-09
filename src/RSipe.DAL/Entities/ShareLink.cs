namespace RSipe.DAL.Entities;

/// <summary>
/// The read-only link of a published recipe, at <c>/r/{code}</c>. A recipe has at most one. Stopping a
/// link deletes its row; a new link replaces the code. The database deletes the link with its recipe.
/// </summary>
public sealed class ShareLink
{
    /// <summary>The length of <see cref="Code"/>: 128 random bits as base64url.</summary>
    public const int CodeLength = 22;

    public int Id { get; set; }

    public int RecipeId { get; set; }

    public Recipe Recipe { get; set; } = null!;

    /// <summary>
    /// The secret in the link. Stored as it is, not as a hash: the share panel shows the link again,
    /// and the code only opens what the recipe page shows any member.
    /// </summary>
    public string Code { get; set; } = "";

    /// <summary>Whether the shared page names the author. Any member can change it.</summary>
    public bool ShowAuthor { get; set; }

    /// <summary>When this code was made.</summary>
    public DateTime CreatedAt { get; set; }

    /// <summary>The member who made this code.</summary>
    public int CreatedById { get; set; }
}

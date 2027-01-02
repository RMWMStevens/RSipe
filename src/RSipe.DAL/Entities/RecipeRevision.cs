namespace RSipe.DAL.Entities;

/// <summary>
/// A recipe as it was before a new round of editing: the "version" of its history. The author reads it, and the admin once the
/// recipe is published. <see cref="Recipe.Version"/> is something else: the number that stops a stale save. The database deletes a revision with
/// its recipe; a member who leaves keeps their published recipes, so leaving deletes their revisions by hand.
/// </summary>
public sealed class RecipeRevision
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    /// <summary>When the recipe was last changed before this state was replaced. UTC.</summary>
    public DateTime SavedAt { get; set; }

    /// <summary>The recipe in the shape of a save, with the names of its ingredients, as JSON.</summary>
    public string Json { get; set; } = "";
}

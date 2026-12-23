namespace RSipe.DAL.Entities;

/// <summary>
/// A member's rating of a published recipe: at most one per member and recipe, with four rows of stars.
/// <see cref="WouldMakeAgain"/> is needed and is the recipe's one number; the other three may stay empty.
/// The rating keeps the variation the member picked: a contributed one by its id, an author's one by its name,
/// because the author's save makes the variations anew. Neither column is a foreign key: a deleted variation
/// leaves the rating. The database deletes a rating with its recipe; the member's row stays when they leave,
/// so leaving deletes the ratings by hand.
/// </summary>
public sealed class RecipeRating
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public int UserId { get; set; }

    public int? ContributedVariationId { get; set; }

    public string? AuthorVariationName { get; set; }

    public int WouldMakeAgain { get; set; }

    public int? Taste { get; set; }

    public int? TimeRight { get; set; }

    public int? Ease { get; set; }

    public DateTime UpdatedAt { get; set; }
}

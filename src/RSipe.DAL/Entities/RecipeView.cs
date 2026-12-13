namespace RSipe.DAL.Entities;

/// <summary>
/// A member's opening of a recipe page, counted once per member, recipe and day (UTC). The number of rows of a
/// recipe is its view count; the last <see cref="LastOpenedAt"/> of a member is when they opened it last. The
/// database deletes the rows with their recipe and their member; the member's row stays when they leave, so
/// leaving deletes them by hand.
/// </summary>
public sealed class RecipeView
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public int UserId { get; set; }

    /// <summary>The UTC day of the opening.</summary>
    public DateOnly Day { get; set; }

    /// <summary>The latest opening of that day.</summary>
    public DateTime LastOpenedAt { get; set; }
}

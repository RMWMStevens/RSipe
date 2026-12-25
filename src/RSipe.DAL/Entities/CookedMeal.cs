namespace RSipe.DAL.Entities;

/// <summary>
/// A member's marking of a recipe as cooked, one row per member, recipe and day. The rows say who ate what, and
/// are used only for the week plan's tick, the "Suggested" order and the days on which the Cooked sheet starts At
/// home at 0; no page says who ate. The database deletes the rows with their recipe and their member; the member's
/// row stays when they leave, so leaving deletes them by hand.
/// A member whose "Remember what I ate" switch is off has no rows, and nobody can mark them.
/// </summary>
public sealed class CookedMeal
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public int UserId { get; set; }

    /// <summary>The day the member ate the recipe, as the member's device gave it.</summary>
    public DateOnly Day { get; set; }
}

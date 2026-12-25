namespace RSipe.DAL.Entities;

/// <summary>
/// A member's marking of a recipe as cooked, one row per member, recipe and day. The rows say who ate what, and
/// are used only for the week plan's tick, the "Suggested" order, the "Last cooked" filter, the days on which the
/// Cooked sheet starts At home at 0 and the Statistics page, which shows sums and recipes only, never who ate or a
/// day. The database deletes the rows with their recipe and their member; the member's row stays when they leave, so
/// leaving deletes them by hand.
/// A member whose "Remember what I ate" switch is off has no rows, and nobody can mark them.
/// </summary>
public sealed class CookedMeal
{
    public int Id { get; set; }

    public int RecipeId { get; set; }

    public int UserId { get; set; }

    /// <summary>The day the member ate the recipe, as the member's device gave it.</summary>
    public DateOnly Day { get; set; }

    /// <summary>
    /// What the offers took off this meal, in cents, worked out when it was marked: the whole meal's amount, the same
    /// on every row of one save. 0 without an offer.
    /// </summary>
    public int SavedCents { get; set; }
}

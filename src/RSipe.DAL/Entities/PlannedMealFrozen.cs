namespace RSipe.DAL.Entities;

/// <summary>
/// An ingredient of a planned meal that the cook takes from the freezer. Kept by catalogue id, not by recipe line, so an
/// edit of the recipe leaves it alone; the week plan ignores an id the recipe has no line for. The database deletes the
/// row with its meal.
/// </summary>
public sealed class PlannedMealFrozen
{
    public int Id { get; set; }

    public int MealId { get; set; }

    public int IngredientId { get; set; }
}

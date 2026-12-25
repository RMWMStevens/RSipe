namespace RSipe.DAL.Entities;

/// <summary>
/// An ingredient the guests of a planned meal leave out. With <see cref="PlannedMeal.GuestDiet"/> and
/// <see cref="PlannedMeal.GuestAllergens"/> it is the meal's guest rules, which hold no name. The database deletes the
/// row with its meal.
/// </summary>
public sealed class PlannedMealGuestIngredient
{
    public int Id { get; set; }

    public int MealId { get; set; }

    public int IngredientId { get; set; }
}

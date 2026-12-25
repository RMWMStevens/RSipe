using RSipe.Lib.Ingredients;
using RSipe.Lib.Week;

namespace RSipe.DAL.Entities;

/// <summary>
/// A meal of a week plan: a recipe cooked on <see cref="Day"/>, covering <see cref="Days"/> days. It belongs to a group's plan
/// (<see cref="GroupId"/>) or to a member's own "Only me" plan (<see cref="OwnerId"/>): exactly one of the two is set. The
/// database deletes the meal with its group and with its recipe. A member's row stays when they leave, so leaving deletes
/// their own plan by hand. The ingredients ticked "from the freezer" are the <see cref="Frozen"/> rows.
/// See docs/features/week-plan.md.
/// </summary>
public sealed class PlannedMeal
{
    public int Id { get; set; }

    public int? GroupId { get; set; }

    public int? OwnerId { get; set; }

    public int RecipeId { get; set; }

    /// <summary>The cooking day, which is day 1 of the meal.</summary>
    public DateOnly Day { get; set; }

    /// <summary>1 to <see cref="WeekRules.DaysMax"/>.</summary>
    public int Days { get; set; }

    /// <summary>1 to <see cref="WeekRules.PeopleMax"/>.</summary>
    public int People { get; set; }

    /// <summary>The servings in the recipe's yield unit.</summary>
    public decimal Servings { get; set; }

    public DateTime CreatedAt { get; set; }

    public List<PlannedMealFrozen> Frozen { get; set; } = [];

    /// <summary>The diet of the guests of the meal; <see langword="null"/> for none.</summary>
    public DietLevel? GuestDiet { get; set; }

    /// <summary>The allergens the guests leave out; <see langword="null"/> for none.</summary>
    public Allergens? GuestAllergens { get; set; }

    public List<PlannedMealGuestIngredient> GuestIngredients { get; set; } = [];
}

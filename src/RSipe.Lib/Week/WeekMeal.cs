using RSipe.Lib.Food;

namespace RSipe.Lib.Week;

/// <summary>
/// One meal of a week plan: a recipe cooked on <see cref="Day"/> that covers <see cref="Days"/> days. The plan is a
/// group's (<see cref="GroupId"/>) or, when that is empty, the caller's own "Only me" plan.
/// <see cref="Servings"/> is in the recipe's yield unit. <see cref="FrozenIngredientIds"/> are the catalogue ingredients
/// the cook takes from the freezer for this meal. <see cref="MarkedCooked"/> is true when someone of the plan has the recipe
/// marked as cooked on its cooking day (<see cref="Day"/>), wherever it was marked. <see cref="Guests"/> are the rules of
/// guests without an account, <see langword="null"/> for none: the recipe opened from the meal and the shopping list use them.
/// </summary>
public sealed record WeekMeal(
    int Id,
    int? GroupId,
    int RecipeId,
    DateOnly Day,
    int Days,
    int People,
    decimal Servings,
    int[] FrozenIngredientIds,
    bool MarkedCooked = false,
    GuestRules? Guests = null)
{
    /// <summary>The last day the meal covers.</summary>
    public DateOnly LastDay => Day.AddDays(Days - 1);

    /// <summary>True when the meal is cooked or eaten on <paramref name="day"/>.</summary>
    public bool Covers(DateOnly day) => day >= Day && day <= LastDay;
}

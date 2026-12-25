using RSipe.Lib.Food;

namespace RSipe.Lib.Week;

/// <summary>
/// The body of an add or a change of a meal. A change keeps the stored plan and recipe and reads only the other fields,
/// so <paramref name="GroupId"/> and <paramref name="RecipeId"/> matter for an add alone. A null
/// <paramref name="GroupId"/> is the caller's "Only me" plan. A null <paramref name="Guests"/> keeps the stored guest
/// rules, so an app that does not know them keeps them; empty rules clear them, but for an ingredient the caller may not
/// see, which stays.
/// </summary>
public sealed record WeekMealRequest(
    int? GroupId,
    int RecipeId,
    DateOnly Day,
    int Days,
    int People,
    decimal Servings,
    int[] FrozenIngredientIds,
    GuestRules? Guests = null);

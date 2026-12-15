namespace RSipe.Lib.Week;

/// <summary>
/// The body of an add or a change of a meal. A change keeps the stored plan and recipe and reads only the other fields,
/// so <paramref name="GroupId"/> and <paramref name="RecipeId"/> matter for an add alone. A null
/// <paramref name="GroupId"/> is the caller's "Only me" plan.
/// </summary>
public sealed record WeekMealRequest(
    int? GroupId,
    int RecipeId,
    DateOnly Day,
    int Days,
    int People,
    decimal Servings,
    int[] FrozenIngredientIds);

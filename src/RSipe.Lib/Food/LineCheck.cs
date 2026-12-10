using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Food;

/// <summary>
/// The answer for one ingredient: the status, and for <see cref="FoodRuleStatus.Avoid"/> why. A line can
/// have several reasons: <see cref="Named"/> (an ingredient rule), the avoided <see cref="Allergens"/> it
/// has, and <see cref="BreaksDiet"/>.
/// </summary>
public sealed record LineCheck(FoodRuleStatus Status, bool Named, Allergens Allergens, bool BreaksDiet)
{
    public static LineCheck Fits { get; } = new(FoodRuleStatus.Fits, false, Allergens.None, false);
}

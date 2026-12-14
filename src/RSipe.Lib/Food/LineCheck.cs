using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Food;

/// <summary>
/// The answer for one ingredient: the status, and for <see cref="FoodRuleStatus.Avoid"/> why. A line can
/// have several reasons: <see cref="Named"/> (an ingredient rule), the avoided <see cref="Allergens"/> it
/// has, and <see cref="BreaksDiet"/>. <see cref="FromGroup"/> is true when only the member's default group
/// avoids the ingredient: the other reasons then stay empty, because they would show the rules of the group's members.
/// </summary>
public sealed record LineCheck(FoodRuleStatus Status, bool Named, Allergens Allergens, bool BreaksDiet, bool FromGroup = false)
{
    public static LineCheck Fits { get; } = new(FoodRuleStatus.Fits, false, Allergens.None, false);
}

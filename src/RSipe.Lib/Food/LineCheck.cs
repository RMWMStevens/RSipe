using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Food;

/// <summary>What the food rules say about one ingredient line.</summary>
public enum FoodRuleStatus
{
    /// <summary>The rules say nothing about it.</summary>
    Fits,

    /// <summary>The ingredient breaks an avoid rule or the diet: leave it out.</summary>
    Avoid,

    /// <summary>The catalogue has no labels to check an allergen rule or the diet against.</summary>
    Check,

    /// <summary>The member does not like it. A quiet note, no warning.</summary>
    Dislike,
}

/// <summary>
/// The answer for one ingredient: the status, and for <see cref="FoodRuleStatus.Avoid"/> why. A line can
/// have several reasons: <see cref="Named"/> (an ingredient rule), the avoided <see cref="Allergens"/> it
/// has, and <see cref="BreaksDiet"/>.
/// </summary>
public sealed record LineCheck(FoodRuleStatus Status, bool Named, Allergens Allergens, bool BreaksDiet)
{
    public static LineCheck Fits { get; } = new(FoodRuleStatus.Fits, false, Allergens.None, false);
}

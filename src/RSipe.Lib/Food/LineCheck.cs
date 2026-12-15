using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Food;

/// <summary>
/// The answer for one ingredient: the status, and for <see cref="FoodRuleStatus.Avoid"/> why. A line can
/// have several reasons: <see cref="Named"/> (an ingredient rule), the avoided <see cref="Allergens"/> it
/// has, and <see cref="BreaksDiet"/>. <see cref="Others"/> holds the reasons from the member's default group when
/// the member's own rules do not avoid the ingredient: the other reasons then stay empty, because they are the
/// member's own.
/// </summary>
public sealed record LineCheck(FoodRuleStatus Status, bool Named, Allergens Allergens, bool BreaksDiet, IReadOnlyList<OtherReason>? Others = null)
{
    public static LineCheck Fits { get; } = new(FoodRuleStatus.Fits, false, Allergens.None, false);

    /// <summary>
    /// For <see cref="FoodRuleStatus.Dislike"/>: the names of the other people eating who don't like the ingredient.
    /// </summary>
    public IReadOnlyList<string>? DislikedBy { get; init; }

    /// <summary>True when only others don't like the ingredient: the member does.</summary>
    public bool OnlyOthersDislike { get; init; }
}

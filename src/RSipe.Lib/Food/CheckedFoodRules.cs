using System.Text.Json.Serialization;

namespace RSipe.Lib.Food;

/// <summary>
/// The food rules a member's checks use: their own, and the part of the others eating (the Who's eating pick; without one,
/// the default group). Only the member sees them.
/// The group part leaves out the member's own rules, so a change of the member's own rules does not make it old.
/// </summary>
/// <param name="Mine">The member's own rules, as <c>GET /api/v1/me/food-rules</c> gives them.</param>
/// <param name="Group">What the others eating add; <see langword="null"/> when the member checks against only their own rules.</param>
public sealed record CheckedFoodRules(FoodRules Mine, GroupFoodRulePart? Group)
{
    /// <summary>No rules at all.</summary>
    public static CheckedFoodRules None { get; } = new(FoodRules.None, null);

    /// <summary>The rules every check reads: the own rules and the group part as one set.</summary>
    [JsonIgnore]
    public FoodRules Merged => FoodRuleMerge.Merge(Mine, Group);
}

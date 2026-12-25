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

    /// <summary>
    /// The rules of guests without an account, from the list's filters or a week plan meal; <see langword="null"/> for none.
    /// The client puts them here for one recipe: the API never sends them.
    /// </summary>
    [JsonIgnore]
    public GuestRules? Guests { get; init; }

    /// <summary>True when <see cref="Guests"/> come from a week plan meal, not from the filters: the reason names them so.</summary>
    [JsonIgnore]
    public bool GuestsOfMeal { get; init; }

    /// <summary>The rules every check reads: the own rules, the group part and the guests' rules as one set.</summary>
    [JsonIgnore]
    public FoodRules Merged => Guests is { } guests ? guests.Stricter(FoodRuleMerge.Merge(Mine, Group)) : FoodRuleMerge.Merge(Mine, Group);
}

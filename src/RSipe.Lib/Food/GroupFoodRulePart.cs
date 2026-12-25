using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>
/// What the others eating add to the member's own food rules in their checks: a group (the pick, or without one the
/// default group) or picked people. Only people who accepted the group and share their rules are in it, and the
/// group's own extra rules. It comes in two forms: the merge of all of
/// them (<paramref name="Diet"/>, <paramref name="AvoidAllergens"/>, <paramref name="AvoidIngredients"/> and
/// <see cref="SpiceMax"/>, for clients that do not name people), and the same rules per person and for the group (<see cref="People"/>, <see cref="Extra"/>),
/// so a warning can say whose rule it is. A member who has not accepted yet, or who does not share, is only a name in
/// <see cref="Invited"/> or <see cref="NotSharing"/>: no rule of theirs is in any field. Only the member's own checks
/// read it, from <c>GET /api/v1/me/checked-food-rules</c>, and the group page, from
/// <c>GET /api/v1/groups/{id}/people-food-rules</c>.
/// </summary>
/// <param name="GroupId">The group; 0 for picked people.</param>
/// <param name="GroupName">The name of the group, which warnings say as "rule of group {name}"; empty for picked people.</param>
/// <param name="Diet">The strictest diet of the group's extra rules and its other people; <see langword="null"/> for none.</param>
/// <param name="AvoidAllergens">The allergens to avoid, as flags.</param>
/// <param name="AvoidIngredients">Catalogue ingredients to avoid.</param>
public sealed record GroupFoodRulePart(
    int GroupId,
    string GroupName,
    DietLevel? Diet,
    Allergens AvoidAllergens,
    IReadOnlyList<IngredientName> AvoidIngredients)
{
    /// <summary>The extra rules of the group itself.</summary>
    public FoodRules Extra { get; init; } = FoodRules.None;

    /// <summary>The lowest spice limit of the group's extra rules and its other people; <see cref="RecipeSpice.None"/> for none.</summary>
    public RecipeSpice SpiceMax { get; init; }

    /// <summary>The rules of each person who accepted the group and shares them, by name.</summary>
    public IReadOnlyList<GroupPersonRules> People { get; init; } = [];

    /// <summary>The names of the people who accepted the group and do not share their rules.</summary>
    public IReadOnlyList<string> NotSharing { get; init; } = [];

    /// <summary>The names of the people who have not accepted the invite yet.</summary>
    public IReadOnlyList<string> Invited { get; init; } = [];
}

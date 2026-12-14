using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>
/// What a member's default group adds to the member's own food rules in their checks: the extra rules set on the
/// group, and the diet, allergens and avoided ingredients of the other members. It never says which member a rule
/// comes from. Only the member's own checks read it, from <c>GET /api/v1/me/checked-food-rules</c>.
/// </summary>
/// <param name="GroupId">The default group.</param>
/// <param name="GroupName">The name of the group: warnings say "rule of group {name}".</param>
/// <param name="Diet">The strictest diet of the group's extra rules and its other members; <see langword="null"/> for none.</param>
/// <param name="AvoidAllergens">The allergens to avoid, as flags.</param>
/// <param name="AvoidIngredients">Catalogue ingredients to avoid.</param>
public sealed record GroupFoodRulePart(
    int GroupId,
    string GroupName,
    DietLevel? Diet,
    Allergens AvoidAllergens,
    IReadOnlyList<IngredientName> AvoidIngredients);

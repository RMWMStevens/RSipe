using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>
/// The body of <c>PUT /api/v1/groups/{id}/food-rules</c>: all the extra rules of the group, which replace the stored
/// ones. A group has no dislikes.
/// </summary>
/// <param name="Diet">Vegetarian or Vegan; <see langword="null"/> for none.</param>
/// <param name="AvoidAllergens">The allergens to avoid, as flags.</param>
/// <param name="AvoidIngredients">Catalogue ingredient ids to avoid.</param>
/// <param name="SpiceMax">The spiciest recipe without a warning (Not spicy, Mild or Medium); <see cref="RecipeSpice.None"/> for no limit, <see langword="null"/> keeps the stored one, so an older client never clears it.</param>
public sealed record GroupFoodRulesSave(DietLevel? Diet, Allergens AvoidAllergens, IReadOnlyList<int> AvoidIngredients, RecipeSpice? SpiceMax = null)
{
    /// <summary>The save as a member's save with no dislikes, so one set of checks (<see cref="FoodRulesRules.Check"/>) serves both.</summary>
    public FoodRulesSave AsFoodRulesSave() => new(Diet, AvoidAllergens, AvoidIngredients, [], SpiceMax: SpiceMax);
}

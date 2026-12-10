using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Food;

/// <summary>
/// The body of <c>PUT /api/v1/me/food-rules</c>: all of the member's rules, which replace the stored ones.
/// </summary>
/// <param name="Diet">Vegetarian or Vegan; <see langword="null"/> for none.</param>
/// <param name="AvoidAllergens">The allergens to avoid, as flags.</param>
/// <param name="AvoidIngredients">Catalogue ingredient ids to avoid.</param>
/// <param name="DislikeIngredients">Catalogue ingredient ids the member does not like.</param>
public sealed record FoodRulesSave(
    DietLevel? Diet,
    Allergens AvoidAllergens,
    IReadOnlyList<int> AvoidIngredients,
    IReadOnlyList<int> DislikeIngredients);

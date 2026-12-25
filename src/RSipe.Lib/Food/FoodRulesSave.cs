using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>
/// The body of <c>PUT /api/v1/me/food-rules</c>: all of the member's rules, which replace the stored ones.
/// </summary>
/// <param name="Diet">Vegetarian or Vegan; <see langword="null"/> for none.</param>
/// <param name="AvoidAllergens">The allergens to avoid, as flags.</param>
/// <param name="AvoidIngredients">Catalogue ingredient ids to avoid.</param>
/// <param name="DislikeIngredients">Catalogue ingredient ids the member does not like.</param>
/// <param name="ShareWithGroups">Whether the rules count in the checks of the member's groups; <see langword="null"/> keeps the stored choice, so an older client never switches it back on.</param>
/// <param name="RememberWhatIAte">Whether "Cooked" keeps what the member ate; <see langword="null"/> keeps the stored choice. Off deletes the member's cooked rows at once.</param>
/// <param name="SpiceMax">The spiciest recipe without a warning (Not spicy, Mild or Medium); <see cref="RecipeSpice.None"/> for no limit, <see langword="null"/> keeps the stored one, so an older client never clears it.</param>
public sealed record FoodRulesSave(
    DietLevel? Diet,
    Allergens AvoidAllergens,
    IReadOnlyList<int> AvoidIngredients,
    IReadOnlyList<int> DislikeIngredients,
    bool? ShareWithGroups = null,
    bool? RememberWhatIAte = null,
    RecipeSpice? SpiceMax = null);

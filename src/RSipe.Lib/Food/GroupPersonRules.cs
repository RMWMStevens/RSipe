using System.Text.Json.Serialization;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>
/// The food rules of one person in a group, for the checks of a groupmate: only a member who accepted the group and
/// shares their rules is here. Dislikes are never part of it.
/// </summary>
/// <param name="UserId">The member.</param>
/// <param name="Name">The display name: warnings say whose rule it is.</param>
/// <param name="Diet">Vegetarian or Vegan; <see langword="null"/> for none.</param>
/// <param name="AvoidAllergens">The allergens to avoid, as flags.</param>
/// <param name="AvoidIngredients">Catalogue ingredients to avoid, as far as the reader may see them.</param>
public sealed record GroupPersonRules(
    int UserId,
    string Name,
    DietLevel? Diet,
    Allergens AvoidAllergens,
    IReadOnlyList<IngredientName> AvoidIngredients)
{
    /// <summary>The rules as the check of one ingredient reads them.</summary>
    [JsonIgnore]
    public FoodRules Rules => new(Diet, AvoidAllergens, AvoidIngredients, []);
}

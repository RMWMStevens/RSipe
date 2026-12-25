using System.Text.Json.Serialization;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>
/// The food rules of one person in a group, for the checks of a groupmate: only a member who accepted the group and
/// shares their rules is here.
/// </summary>
/// <param name="UserId">The member.</param>
/// <param name="Name">The display name: warnings say whose rule it is.</param>
/// <param name="Diet">Vegetarian or Vegan; <see langword="null"/> for none.</param>
/// <param name="AvoidAllergens">The allergens to avoid, as flags.</param>
/// <param name="AvoidIngredients">Catalogue ingredients to avoid, as far as the reader may see them.</param>
/// <param name="SpiceMax">The spiciest recipe without a warning; <see cref="RecipeSpice.None"/> for no limit.</param>
public sealed record GroupPersonRules(
    int UserId,
    string Name,
    DietLevel? Diet,
    Allergens AvoidAllergens,
    IReadOnlyList<IngredientName> AvoidIngredients,
    RecipeSpice SpiceMax = RecipeSpice.None)
{
    /// <summary>Catalogue ingredients the person does not like, as far as the reader may see them: a note by name, never a warning.</summary>
    public IReadOnlyList<IngredientName> DislikeIngredients { get; init; } = [];

    /// <summary>The rules that can make a warning, as the check of one ingredient reads them: no dislikes.</summary>
    [JsonIgnore]
    public FoodRules Rules => new(Diet, AvoidAllergens, AvoidIngredients, []);
}

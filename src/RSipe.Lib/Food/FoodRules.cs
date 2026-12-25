using System.Text.Json.Serialization;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>
/// A member's food rules, as <c>GET /api/v1/me/food-rules</c> returns them. Only the member changes them; while sharing
/// is on, the people in a group they accepted see them. Also the shape of a group's extra rules
/// (<c>GET /api/v1/groups/{id}/food-rules</c>).
/// </summary>
/// <param name="Diet">Vegetarian or Vegan; <see langword="null"/> for none.</param>
/// <param name="AvoidAllergens">The allergens to avoid, as flags.</param>
/// <param name="AvoidIngredients">Catalogue ingredients to avoid.</param>
/// <param name="DislikeIngredients">Catalogue ingredients the member does not like: a quiet note, never a warning.</param>
/// <param name="ShareWithGroups">Whether the member's rules count in the checks of the people in their groups. Only a member's own rules say it; it stays on for a group's extra rules.</param>
/// <param name="RememberWhatIAte">Whether "Cooked" keeps what the member ate (the recipe and the day, 12 months, for the week plan's tick, to suggest, for the "Last cooked" filter, so nothing is taken off At home twice, and for Statistics). Off deletes what was kept, and nobody can mark the member. Only a member's own rules say it.</param>
/// <param name="SpiceMax">The spiciest recipe that gives no warning, from Not spicy to Medium; <see cref="RecipeSpice.None"/> for no limit. A limit is no ingredient rule: it swaps nothing and is not in <see cref="HasAvoidRules"/>.</param>
public sealed record FoodRules(
    DietLevel? Diet,
    Allergens AvoidAllergens,
    IReadOnlyList<IngredientName> AvoidIngredients,
    IReadOnlyList<IngredientName> DislikeIngredients,
    bool ShareWithGroups = true,
    bool RememberWhatIAte = true,
    RecipeSpice SpiceMax = RecipeSpice.None)
{
    /// <summary>No diet and no rules.</summary>
    public static FoodRules None { get; } = new(null, Allergens.None, [], []);

    /// <summary>Returns the allergens of the stored avoid-allergen rules as one set of flags. A rule row always holds its allergen.</summary>
    public static Allergens UnionOf(IEnumerable<Allergens?> flags) => flags.Aggregate(Allergens.None, (all, one) => all | one!.Value);

    /// <summary>True when the member has a diet or at least one rule.</summary>
    [JsonIgnore]
    public bool HasRules => HasAvoidRules || DislikeIngredients.Count > 0;

    /// <summary>
    /// True when the member has a diet or an avoid rule: what the swaps and the ingredient marks look at. The list mark
    /// and the "Fits my food rules" filter also look at <see cref="SpiceMax"/>. A dislike alone is no avoid rule.
    /// </summary>
    [JsonIgnore]
    public bool HasAvoidRules => Diet is not null || AvoidAllergens != Allergens.None || AvoidIngredients.Count > 0;
}

using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>
/// Puts the rules of a member and of the others eating together: the strictest diet, every allergen, every
/// avoided ingredient and the lowest spice limit. The merged dislikes are the member's own: others' dislikes are a note by name
/// (<see cref="FoodRuleCheck"/>), never part of a warning. The server's list check does the same with ids
/// (<see cref="Strictest"/>, <see cref="Lowest"/>), so the list and the recipe page agree.
/// </summary>
public static class FoodRuleMerge
{
    /// <summary>Returns the strictest of two diets: Vegan before Vegetarian before none. <see cref="DietLevel"/> is ordered by strictness.</summary>
    public static DietLevel? Strictest(DietLevel? first, DietLevel? second) =>
        first is null ? second : second is null ? first : first.Value <= second.Value ? first : second;

    /// <summary>Returns the lower of two spice limits. <see cref="RecipeSpice.None"/> is no limit, so the other one counts.</summary>
    public static RecipeSpice Lowest(RecipeSpice first, RecipeSpice second) =>
        first == RecipeSpice.None ? second : second == RecipeSpice.None ? first : first <= second ? first : second;

    /// <summary>Returns the rules the member's checks use. Without a group part, that is <paramref name="mine"/> itself.</summary>
    public static FoodRules Merge(FoodRules mine, GroupFoodRulePart? group) =>
        group is null
            ? mine
            : new FoodRules(
                Strictest(mine.Diet, group.Diet),
                mine.AvoidAllergens | group.AvoidAllergens,
                [.. mine.AvoidIngredients.Concat(group.AvoidIngredients).DistinctBy(ingredient => ingredient.Id)],
                mine.DislikeIngredients,
                SpiceMax: Lowest(mine.SpiceMax, group.SpiceMax));
}

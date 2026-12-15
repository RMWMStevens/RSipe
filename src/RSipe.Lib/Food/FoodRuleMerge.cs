using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Food;

/// <summary>
/// Puts the rules of a member and of the others eating together: the strictest diet, every allergen and every
/// avoided ingredient. The merged dislikes are the member's own: others' dislikes are a note by name
/// (<see cref="FoodRuleCheck"/>), never part of a warning. The server's list check does the same with ids
/// (<see cref="Strictest"/>), so the list and the recipe page agree.
/// </summary>
public static class FoodRuleMerge
{
    /// <summary>Returns the strictest of two diets: Vegan before Vegetarian before none. <see cref="DietLevel"/> is ordered by strictness.</summary>
    public static DietLevel? Strictest(DietLevel? first, DietLevel? second) =>
        first is null ? second : second is null ? first : first.Value <= second.Value ? first : second;

    /// <summary>Returns the rules the member's checks use. Without a group part, that is <paramref name="mine"/> itself.</summary>
    public static FoodRules Merge(FoodRules mine, GroupFoodRulePart? group) =>
        group is null
            ? mine
            : new FoodRules(
                Strictest(mine.Diet, group.Diet),
                mine.AvoidAllergens | group.AvoidAllergens,
                [.. mine.AvoidIngredients.Concat(group.AvoidIngredients).DistinctBy(ingredient => ingredient.Id)],
                mine.DislikeIngredients);
}

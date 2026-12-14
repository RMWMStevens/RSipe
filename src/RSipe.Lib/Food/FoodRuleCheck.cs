using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>Checks one ingredient against a member's food rules.</summary>
public static class FoodRuleCheck
{
    /// <summary>
    /// Returns what the rules say about <paramref name="ingredient"/>. Avoid wins over Check, and Check over
    /// Dislike: health comes before taste. An ingredient with no known allergens or diet can't be checked
    /// against a rule that needs them, so it is a Check, unless another rule already makes it an Avoid.
    /// Vegetarian avoids Fish and Meat; Vegan avoids everything but Vegan.
    /// </summary>
    public static LineCheck Of(FoodRules rules, IngredientName ingredient)
    {
        var named = rules.AvoidIngredients.Any(avoided => avoided.Id == ingredient.Id);
        var allergens = ingredient.Allergens is { } has ? has & rules.AvoidAllergens : Allergens.None;
        var breaksDiet = rules.Diet is { } diet && ingredient.Diet is { } level && level > diet;
        if (named || allergens != Allergens.None || breaksDiet)
            return new LineCheck(FoodRuleStatus.Avoid, named, allergens, breaksDiet);

        if ((rules.AvoidAllergens != Allergens.None && ingredient.Allergens is null) || (rules.Diet is not null && ingredient.Diet is null))
            return new LineCheck(FoodRuleStatus.Check, false, Allergens.None, false);

        return rules.DislikeIngredients.Any(disliked => disliked.Id == ingredient.Id)
            ? new LineCheck(FoodRuleStatus.Dislike, false, Allergens.None, false)
            : LineCheck.Fits;
    }

    /// <summary>
    /// Returns what the member's rules and their default group say about <paramref name="ingredient"/>, where
    /// <paramref name="merged"/> is <see cref="FoodRuleMerge.Merge"/> of <paramref name="mine"/> and the group part. An
    /// avoid by the member's own rules is reported as it is for the member alone. An avoid that only the group makes
    /// has <see cref="LineCheck.FromGroup"/> and no reasons: they would show the rules of the group's members.
    /// </summary>
    public static LineCheck Of(FoodRules mine, FoodRules merged, IngredientName ingredient)
    {
        var own = Of(mine, ingredient);
        if (own.Status == FoodRuleStatus.Avoid)
            return own;

        var all = Of(merged, ingredient);
        return all.Status == FoodRuleStatus.Avoid ? new LineCheck(FoodRuleStatus.Avoid, false, Allergens.None, false, FromGroup: true) : all;
    }
}

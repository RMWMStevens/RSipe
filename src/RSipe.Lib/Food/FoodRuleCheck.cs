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
    /// Returns what the member's rules (made stricter by any guests) and the rules of the others eating say about <paramref name="ingredient"/>, where
    /// <paramref name="merged"/> is <see cref="FoodRuleMerge.Merge"/> of <paramref name="mine"/> and the group part. An
    /// avoid by the member's own rules is reported as it is for the member alone. An avoid that only the others make
    /// has <see cref="LineCheck.Others"/>: the people (or the group) whose rule it is, and why. A line nobody avoids or
    /// has to check, which others don't like, has <see cref="LineCheck.DislikedBy"/>.
    /// </summary>
    public static LineCheck Of(FoodRules mine, FoodRules merged, GroupFoodRulePart? group, IngredientName ingredient, GuestRules? guests = null, bool guestsOfMeal = false)
    {
        var own = Of(mine, ingredient);
        if (own.Status == FoodRuleStatus.Avoid)
            return own;

        var all = Of(merged, ingredient);
        if (all.Status == FoodRuleStatus.Check)
            return all;

        if (all.Status != FoodRuleStatus.Avoid)
        {
            string[] disliking = group is null
                ? []
                : [.. group.People.Where(person => person.DislikeIngredients.Any(disliked => disliked.Id == ingredient.Id)).Select(person => person.Name)];
            return disliking.Length == 0
                ? all
                : new LineCheck(FoodRuleStatus.Dislike, false, Allergens.None, false) { DislikedBy = disliking, OnlyOthersDislike = all.Status != FoodRuleStatus.Dislike };
        }

        var others = group is null ? [] : OthersAvoiding(group, ingredient);
        if (guests is not null && Of(guests.AsFoodRules(), ingredient).Status == FoodRuleStatus.Avoid)
        {
            others.Add(new OtherReason(guestsOfMeal ? OtherReasonKind.MealGuests : OtherReasonKind.Filters, Allergens.None, []));
        }

        // The merge avoids it, so someone does; a part with no per-person rules still names the group.
        return new LineCheck(FoodRuleStatus.Avoid, false, Allergens.None, false, others.Count > 0 || group is null ? others : [new OtherReason(OtherReasonKind.GroupRule, Allergens.None, [group.GroupName])]);
    }

    // Why each person of the group, and the group itself, avoids the ingredient; people with the same reason share one entry.
    private static List<OtherReason> OthersAvoiding(GroupFoodRulePart group, IngredientName ingredient)
    {
        var found = new List<(OtherReasonKind Kind, Allergens Allergen, List<string> Who)>();
        void Add(OtherReasonKind kind, Allergens allergen, string who)
        {
            var at = found.FindIndex(reason => reason.Kind == kind && reason.Allergen == allergen);
            if (at < 0)
            {
                found.Add((kind, allergen, [who]));
            }
            else
            {
                found[at].Who.Add(who);
            }
        }

        foreach (var person in group.People)
        {
            var check = Of(person.Rules, ingredient);
            if (check.Status != FoodRuleStatus.Avoid)
                continue;

            if (check.Named)
            {
                Add(OtherReasonKind.Rule, Allergens.None, person.Name);
            }
            foreach (var allergen in FoodRulesRules.SingleAllergens.Where(allergen => check.Allergens.HasFlag(allergen)))
            {
                Add(OtherReasonKind.Allergen, allergen, person.Name);
            }
            if (check.BreaksDiet)
            {
                Add(OtherReasonKind.Diet, Allergens.None, person.Name);
            }
        }

        if (Of(group.Extra, ingredient).Status == FoodRuleStatus.Avoid)
        {
            Add(OtherReasonKind.GroupRule, Allergens.None, group.GroupName);
        }

        return [.. found.Select(reason => new OtherReason(reason.Kind, reason.Allergen, reason.Who))];
    }
}

using System.Globalization;
using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Components;

/// <summary>The words of the food rules: allergen names, and why a line is avoided.</summary>
public static class FoodText
{
    public static string Allergen(IStringLocalizer<FoodStrings> text, Allergens allergen) => text[$"Allergen{allergen}"];

    /// <summary>The names of the allergens in <paramref name="allergens"/>, in the middle of a sentence: "milk, gluten".</summary>
    public static string AllergenNames(IStringLocalizer<FoodStrings> text, Allergens allergens) =>
        string.Join(", ", FoodRulesRules.SingleAllergens.Where(allergen => allergens.HasFlag(allergen)).Select(allergen => Allergen(text, allergen).ToLower(CultureInfo.CurrentUICulture)));

    /// <summary>
    /// Why a line is avoided, for the block: "your rule", "milk", "your diet", joined by commas. A line only the
    /// others eating avoid says whose rule it is: "milk: Anna, Ben", "Ben's rule", "Ben's diet", or
    /// "rule of group {name}" for the group's own rule.
    /// </summary>
    public static string Reason(IStringLocalizer<FoodStrings> text, LineCheck check)
    {
        if (check.Others is { Count: > 0 } others)
            return string.Join(", ", others.Select(reason => Other(text, reason)));

        var parts = new List<string>(3);
        if (check.Named)
        {
            parts.Add(text["ReasonRule"]);
        }
        if (check.Allergens != Allergens.None)
        {
            parts.Add(AllergenNames(text, check.Allergens));
        }
        if (check.BreaksDiet)
        {
            parts.Add(text["ReasonDiet"]);
        }

        return string.Join(", ", parts);
    }

    private static string Other(IStringLocalizer<FoodStrings> text, OtherReason reason) => reason.Kind switch
    {
        OtherReasonKind.Allergen => text["ReasonAllergenOf", AllergenNames(text, reason.Allergen), string.Join(", ", reason.Who)],
        OtherReasonKind.Rule => string.Join(", ", reason.Who.Select(who => text["ReasonRuleOf", who].Value)),
        OtherReasonKind.Diet => string.Join(", ", reason.Who.Select(who => text["ReasonDietOf", who].Value)),
        OtherReasonKind.Filters => text["ReasonFilters"],
        OtherReasonKind.MealGuests => text["ReasonMealGuests"],
        _ => text["ReasonGroup", string.Join(", ", reason.Who)],
    };

    /// <summary>The guest rules of a meal as the week page says them: "vegan, no nuts, no mushrooms".</summary>
    public static string Guests(IStringLocalizer<FoodStrings> text, GuestRules rules)
    {
        var parts = new List<string>();
        if (rules.Diet is { } diet)
        {
            parts.Add(text[$"LabelDiet{diet}"].Value.ToLower(CultureInfo.CurrentUICulture));
        }
        parts.AddRange(FoodRulesRules.SingleAllergens.Where(allergen => rules.Allergens.HasFlag(allergen))
            .Select(allergen => text["GuestsNo", AllergenNames(text, allergen)].Value));
        parts.AddRange(rules.Without.Select(ingredient => text["GuestsNo", RecipeText.IngredientName(ingredient, null, Unit.None).ToLower(CultureInfo.CurrentUICulture)].Value));
        return string.Join(", ", parts);
    }

    /// <summary>The label before a line that does not fit: "avoid", "check" or "don't like".</summary>
    public static string Label(IStringLocalizer<FoodStrings> text, FoodRuleStatus status) => status switch
    {
        FoodRuleStatus.Avoid => text["LineAvoid"],
        FoodRuleStatus.Check => text["LineCheck"],
        _ => text["LineDislike"],
    };
}

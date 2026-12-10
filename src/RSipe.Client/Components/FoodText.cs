using System.Globalization;
using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;

namespace RSipe.Client.Components;

/// <summary>The words of the food rules: allergen names, and why a line is avoided.</summary>
public static class FoodText
{
    /// <summary>The 14 allergens, one flag each, in the catalogue's order.</summary>
    public static IReadOnlyList<Allergens> AllAllergens { get; } = [.. Enum.GetValues<Allergens>().Where(allergen => allergen != Allergens.None)];

    public static string Allergen(IStringLocalizer<FoodStrings> text, Allergens allergen) => text[$"Allergen{allergen}"];

    /// <summary>The names of the allergens in <paramref name="allergens"/>, in the middle of a sentence: "milk, gluten".</summary>
    public static string AllergenNames(IStringLocalizer<FoodStrings> text, Allergens allergens) =>
        string.Join(", ", AllAllergens.Where(allergen => allergens.HasFlag(allergen)).Select(allergen => Allergen(text, allergen).ToLower(CultureInfo.CurrentUICulture)));

    /// <summary>Why a line is avoided, for the block: "your rule", "milk", "your diet", joined by commas.</summary>
    public static string Reason(IStringLocalizer<FoodStrings> text, LineCheck check)
    {
        var parts = new List<string>(3);
        if (check.Named)
            parts.Add(text["ReasonRule"]);
        if (check.Allergens != Allergens.None)
            parts.Add(AllergenNames(text, check.Allergens));
        if (check.BreaksDiet)
            parts.Add(text["ReasonDiet"]);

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

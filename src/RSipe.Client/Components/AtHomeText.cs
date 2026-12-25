using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Components;

/// <summary>The words of the At home feature that need a rule: a row of ingredient names and the days an item is planned on.</summary>
public static class AtHomeText
{
    /// <summary>"salmon fillet, spinach": the names in the app's language, in order.</summary>
    public static string Names(IEnumerable<IngredientName> ingredients) =>
        string.Join(", ", ingredients.Select(ingredient => RecipeText.IngredientName(ingredient, null, Unit.None))
            .Order(StringComparer.OrdinalIgnoreCase));

    /// <summary>"Planned: today, Thu, Thu 31 Dec": a day within a week by its name, a later one with its date.</summary>
    public static string Planned(IStringLocalizer<AtHomeStrings> words, IEnumerable<DateOnly> days, DateOnly today) =>
        words["Planned", string.Join(", ", days.Select(day =>
            day == today ? words["PlannedToday"].Value
            : day < today.AddDays(7) ? WeekText.Weekday(day)
            : WeekText.ShortDay(day)))].Value;
}

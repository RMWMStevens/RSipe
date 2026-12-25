using System.Globalization;
using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Components;

/// <summary>The words of the history pages: when a version is from, and how it differs from the recipe now.</summary>
public static class HistoryText
{
    private static readonly (RecipeDiffFields Field, string Key)[] Fields =
    [
        (RecipeDiffFields.Name, "DiffName"),
        (RecipeDiffFields.Description, "DiffDescription"),
        (RecipeDiffFields.Types, "DiffTypes"),
        (RecipeDiffFields.Seasons, "DiffSeasons"),
        (RecipeDiffFields.Style, "DiffStyle"),
        (RecipeDiffFields.Spice, "DiffSpice"),
        (RecipeDiffFields.Yield, "DiffYield"),
        (RecipeDiffFields.ReadyIn, "DiffReadyIn"),
        (RecipeDiffFields.Layout, "DiffLayout"),
        (RecipeDiffFields.Language, "DiffLanguage"),
        (RecipeDiffFields.Source, "DiffSource"),
    ];

    /// <summary>"Sun 20 Dec, 21:14" on the device's clock, for a moment given in UTC.</summary>
    public static string When(DateTime utc) =>
        $"{WeekText.ShortDay(BrowserToday.DayAt(utc))}, {BrowserToday.TimeAt(utc).ToString("HH:mm", CultureInfo.InvariantCulture)}";

    /// <summary>"Different from now: name, 2 ingredients, 1 step", or "Same as now".</summary>
    public static string Differences(IStringLocalizer<Strings> text, RecipeDiff diff)
    {
        var parts = Fields.Where(field => diff.Fields.HasFlag(field.Field)).Select(field => text[field.Key].Value).ToList();
        Count(diff.Ingredients, "DiffIngredients");
        Count(diff.Steps, "DiffSteps");
        Count(diff.Variations, "DiffVariations");
        if (diff.Fields.HasFlag(RecipeDiffFields.IngredientOrder))
        {
            parts.Add(text["DiffIngredientOrder"]);
        }
        if (diff.Fields.HasFlag(RecipeDiffFields.StepOrder))
        {
            parts.Add(text["DiffStepOrder"]);
        }

        return parts.Count == 0 ? text["HistorySame"] : text["HistoryDiffers", string.Join(", ", parts)];

        void Count(int count, string key)
        {
            if (count > 0)
            {
                parts.Add(count == 1 ? text[key + "One"] : text[key, count]);
            }
        }
    }

    /// <summary>True when a restore of the version would change nothing.</summary>
    public static bool IsSame(RecipeDiff diff) =>
        diff is { Fields: RecipeDiffFields.None, Ingredients: 0, Steps: 0, Variations: 0 };
}

using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Components;

/// <summary>The sentences of the import screens, built from counts.</summary>
public static class ImportText
{
    /// <summary>
    /// The text of the banner on page 1: what came in, such as "Imported: 12 ingredients, 6 steps; 3 US
    /// amounts converted; 2 lines to check.", and always the advice to put the steps in the author's
    /// own words. <paramref name="toCheck"/> is how many lines are still marked, which falls as the
    /// author checks them.
    /// </summary>
    public static string Summary(IStringLocalizer<ImportStrings> words, ImportReport report, int toCheck)
    {
        var parts = new List<string> { $"{Count(words, "IngredientsCount", report.Ingredients)}, {Count(words, "StepsCount", report.Steps)}" };
        if (report.UsConverted > 0)
        {
            parts.Add(Count(words, "Converted", report.UsConverted));
        }
        if (toCheck > 0)
        {
            parts.Add(Count(words, "Check", toCheck));
        }

        var sentences = new List<string> { words["SummaryStart", string.Join("; ", parts)] };
        if (report.AiNotAvailable)
        {
            sentences.Add(words["AiNotAvailableNote"]);
        }

        if (report.Cut > 0)
        {
            sentences.Add(words["CutNote"]);
        }
        if (toCheck > 0)
        {
            sentences.Add(words["CheckHint"]);
        }
        sentences.Add(words["OwnWords"]);
        return string.Join(' ', sentences);
    }

    /// <summary>
    /// The hint under the mark of a line read with a US pint, quart, gallon or fluid ounce: "Read as a
    /// US measure: pint. In the UK measure, that is 570 ml." The amount is that of the whole line, not of one unit.
    /// </summary>
    public static string UkHint(IStringLocalizer<ImportStrings> words, IStringLocalizer<Strings> text, UkValue uk) =>
        words["LineCheckUk", words[$"Us{uk.Unit}"], RecipeText.Amount(text, uk.Millilitres, Unit.Millilitre)];

    private static string Count(IStringLocalizer<ImportStrings> words, string key, int count) =>
        count == 1 ? words[key + "One"] : words[key + "Many", count];
}

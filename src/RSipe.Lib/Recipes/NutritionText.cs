using System.Globalization;

namespace RSipe.Lib.Recipes;

/// <summary>Writes the numbers of the nutrition block the same way in the app and on the shared page.</summary>
public static class NutritionText
{
    /// <summary>Returns energy in whole kcal: 538.6 is "539".</summary>
    public static string Kcal(decimal kcal, CultureInfo culture) =>
        Math.Round(kcal, MidpointRounding.AwayFromZero).ToString("0", culture);

    /// <summary>Returns grams to 1 g from 10 g and to 0.1 g below: 12.4 is "12" and 3.26 is "3.3" ("3,3" in Dutch). Under 0.05 g it is "0".</summary>
    public static string Grams(decimal grams, CultureInfo culture)
    {
        if (Math.Round(grams, 0, MidpointRounding.AwayFromZero) >= 10m)
            return Math.Round(grams, 0, MidpointRounding.AwayFromZero).ToString("0", culture);

        var tenths = Math.Round(grams, 1, MidpointRounding.AwayFromZero);
        return tenths == 0 ? "0" : tenths.ToString("0.0", culture);
    }
}

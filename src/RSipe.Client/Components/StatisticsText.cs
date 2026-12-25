using System.Globalization;
using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;

namespace RSipe.Client.Components;

/// <summary>The amounts and periods of the Statistics page, in the current culture.</summary>
public static class StatisticsText
{
    /// <summary>The line of the running month: "About €14", or "Less than €1" for an amount under one euro.</summary>
    public static string SavedNow(IStringLocalizer<StatisticsStrings> text, int cents) =>
        cents is > 0 and < 100 ? text["LessThanOne", Euros(1)] : text["About", Euros(Whole(cents))];

    /// <summary>A month's column: whole euros, or "&lt;1" for an amount under one euro.</summary>
    public static string SavedColumn(int cents) =>
        cents is > 0 and < 100 ? "<1" : Whole(cents).ToString(CultureInfo.CurrentCulture);

    /// <summary>The height of a month's column: its whole euros, and 1 for an amount under one euro.</summary>
    public static int Whole(int cents) =>
        cents is > 0 and < 100 ? 1 : (int)Math.Round(cents / 100m, MidpointRounding.AwayFromZero);

    /// <summary>A month's name, short: "Dec", "dec".</summary>
    public static string Month(DateOnly day) => day.ToString("MMM", CultureInfo.CurrentCulture);

    private static string Euros(int euros) => ((decimal)euros).ToString("C0", CultureInfo.CurrentCulture);
}

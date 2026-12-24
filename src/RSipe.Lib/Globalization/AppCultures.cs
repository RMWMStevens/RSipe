using System.Globalization;

namespace RSipe.Lib.Globalization;

/// <summary>
/// The app's two cultures, Dutch and English, with the formats the app sets itself. The Blazor client
/// ships without .NET's culture data (<c>InvariantGlobalization</c>), which makes it start faster;
/// without these settings a Dutch browser would get "1.5" and English dates.
/// </summary>
/// <remarks>
/// Neutral cultures ("nl", not "nl-NL"): without culture data every culture's parent is the invariant
/// culture, so .NET only finds the Dutch resource files under the name "nl". A third language needs
/// its own method here, next to its resource file. Number, date and currency formats are set. Percentages
/// keep the invariant pattern ("50 %"), with the culture's separators ("12,5 %" in Dutch).
/// </remarks>
public static class AppCultures
{
    /// <summary>Returns the Dutch culture for a language that starts with "nl", and English for any other.</summary>
    public static CultureInfo For(string? language) => IsDutch(language) ? Dutch() : English();

    /// <summary>Returns <see langword="true"/> for a language tag that starts with "nl": the app's one rule for Dutch.</summary>
    public static bool IsDutch(string? language) =>
        language is not null && language.StartsWith("nl", StringComparison.OrdinalIgnoreCase);

    /// <summary>A price as the member reads it: "€2.10" in English, "€ 2,10" in Dutch, in the current culture.</summary>
    public static string Money(decimal amount) => amount.ToString("C2", CultureInfo.CurrentCulture);

    /// <summary>Dutch as written in the Netherlands: "1.234,5", "7-12-2026", "maandag 7 december 2026".</summary>
    public static CultureInfo Dutch()
    {
        var culture = new CultureInfo("nl");

        var numbers = culture.NumberFormat;
        numbers.NumberDecimalSeparator = ",";
        numbers.NumberGroupSeparator = ".";
        numbers.PercentDecimalSeparator = ",";
        numbers.PercentGroupSeparator = ".";
        numbers.CurrencySymbol = "€";
        numbers.CurrencyDecimalSeparator = ",";
        numbers.CurrencyGroupSeparator = ".";
        // "€ 2,10": the symbol, a space, then the number.
        numbers.CurrencyPositivePattern = 2;

        var dates = culture.DateTimeFormat;
        dates.MonthNames = ["januari", "februari", "maart", "april", "mei", "juni", "juli", "augustus", "september", "oktober", "november", "december", ""];
        dates.MonthGenitiveNames = dates.MonthNames;
        dates.AbbreviatedMonthNames = ["jan", "feb", "mrt", "apr", "mei", "jun", "jul", "aug", "sep", "okt", "nov", "dec", ""];
        dates.AbbreviatedMonthGenitiveNames = dates.AbbreviatedMonthNames;
        dates.DayNames = ["zondag", "maandag", "dinsdag", "woensdag", "donderdag", "vrijdag", "zaterdag"];
        dates.AbbreviatedDayNames = ["zo", "ma", "di", "wo", "do", "vr", "za"];
        dates.ShortestDayNames = dates.AbbreviatedDayNames;
        dates.FirstDayOfWeek = DayOfWeek.Monday;
        dates.CalendarWeekRule = CalendarWeekRule.FirstFourDayWeek;
        dates.DateSeparator = "-";
        dates.ShortDatePattern = "d-M-yyyy";
        dates.LongDatePattern = "dddd d MMMM yyyy";
        dates.MonthDayPattern = "d MMMM";
        dates.YearMonthPattern = "MMMM yyyy";
        dates.ShortTimePattern = "HH:mm";
        dates.LongTimePattern = "HH:mm:ss";
        dates.FullDateTimePattern = "dddd d MMMM yyyy HH:mm:ss";
        dates.AMDesignator = "";
        dates.PMDesignator = "";

        return culture;
    }

    /// <summary>
    /// English as written in the United Kingdom, with a 24-hour clock: "07/12/2026", "Monday, 7 December
    /// 2026". The invariant culture already has the English names and number formats.
    /// </summary>
    public static CultureInfo English()
    {
        var culture = new CultureInfo("en");

        var numbers = culture.NumberFormat;
        numbers.CurrencySymbol = "€";
        numbers.CurrencyDecimalSeparator = ".";
        numbers.CurrencyGroupSeparator = ",";
        // "€2.10": the symbol directly before the number.
        numbers.CurrencyPositivePattern = 0;

        var dates = culture.DateTimeFormat;
        dates.FirstDayOfWeek = DayOfWeek.Monday;
        dates.CalendarWeekRule = CalendarWeekRule.FirstFourDayWeek;
        dates.DateSeparator = "/";
        dates.ShortDatePattern = "dd/MM/yyyy";
        dates.LongDatePattern = "dddd, d MMMM yyyy";
        dates.MonthDayPattern = "d MMMM";
        dates.YearMonthPattern = "MMMM yyyy";
        dates.ShortTimePattern = "HH:mm";
        dates.LongTimePattern = "HH:mm:ss";
        dates.FullDateTimePattern = "dddd, d MMMM yyyy HH:mm:ss";

        return culture;
    }
}

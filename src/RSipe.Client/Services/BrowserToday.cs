using System.Globalization;
using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// Days on the device's clock, through js/app.js. The client ships without time zone data, so .NET cannot name the
/// device's day itself. Through <c>[JSImport]</c>, as <see cref="BrowserStorage"/>.
/// </summary>
internal static partial class BrowserToday
{
    /// <summary>Returns the device's day.</summary>
    public static DateOnly Get() => Parse(Today());

    /// <summary>Returns the device's day at a moment given in UTC.</summary>
    public static DateOnly DayAt(DateTime utc) => Parse(LocalDay(new DateTimeOffset(utc, TimeSpan.Zero).ToUnixTimeMilliseconds()));

    /// <summary>Returns the time on the device's clock at a moment given in UTC.</summary>
    public static TimeOnly TimeAt(DateTime utc) => TimeOnly.MinValue.AddMinutes(LocalMinutes(new DateTimeOffset(utc, TimeSpan.Zero).ToUnixTimeMilliseconds()));

    private static DateOnly Parse(string day) => DateOnly.ParseExact(day, "yyyy-MM-dd", CultureInfo.InvariantCulture);

    [JSImport("globalThis.rsipe.today")]
    private static partial string Today();

    [JSImport("globalThis.rsipe.localDay")]
    private static partial string LocalDay(double milliseconds);

    [JSImport("globalThis.rsipe.localMinutes")]
    private static partial int LocalMinutes(double milliseconds);
}

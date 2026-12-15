using System.Globalization;
using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// The day on the device's clock, through js/app.js. The client ships without time-zone data, so .NET cannot name the
/// device's day itself. Through <c>[JSImport]</c>, as <see cref="BrowserStorage"/>.
/// </summary>
internal static partial class BrowserToday
{
    /// <summary>Returns the device's day.</summary>
    public static DateOnly Get() => DateOnly.ParseExact(Text(), "yyyy-MM-dd", CultureInfo.InvariantCulture);

    [JSImport("globalThis.rsipe.today")]
    private static partial string Text();
}

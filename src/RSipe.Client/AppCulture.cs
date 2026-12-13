using System.Globalization;
using System.Runtime.InteropServices.JavaScript;
using RSipe.Lib.Globalization;

namespace RSipe.Client;

/// <summary>
/// Sets the app's culture, Dutch or English, from the language js/app.js picked: the choice kept on the device, else the browser's.
/// The client has no culture data of its own (<c>InvariantGlobalization</c>), so Blazor can't do this.
/// </summary>
internal static partial class AppCulture
{
    public static void Apply()
    {
        var culture = AppCultures.For(Language());
        CultureInfo.DefaultThreadCurrentCulture = culture;
        CultureInfo.DefaultThreadCurrentUICulture = culture;
        CultureInfo.CurrentCulture = culture;
        CultureInfo.CurrentUICulture = culture;
    }

    [JSImport("globalThis.rsipe.language")]
    private static partial string Language();
}

using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// The language choice on this device, kept by js/app.js: <see cref="SameAsDevice"/>, <see cref="Dutch"/>
/// or <see cref="English"/>. js/app.js reads it before the first paint; the Settings page reads and
/// changes it here. A new choice applies at the next start of the app.
/// </summary>
/// <remarks>
/// Through <c>[JSImport]</c>, as <see cref="BrowserTheme"/>: the strings pass as they are, without JSON.
/// </remarks>
internal static partial class BrowserLanguage
{
    public const string SameAsDevice = "system";
    public const string Dutch = "nl";
    public const string English = "en";

    /// <summary>Returns <see cref="SameAsDevice"/>, <see cref="Dutch"/> or <see cref="English"/>.</summary>
    [JSImport("globalThis.rsipe.languageChoice.choice")]
    public static partial string Choice();

    /// <summary>Returns what Same as device gives: <see cref="Dutch"/> or <see cref="English"/>.</summary>
    [JSImport("globalThis.rsipe.languageChoice.device")]
    public static partial string Device();

    /// <summary>Keeps the choice on this device. Returns false when the browser would not keep it.</summary>
    [JSImport("globalThis.rsipe.languageChoice.choose")]
    public static partial bool Choose(string choice);
}

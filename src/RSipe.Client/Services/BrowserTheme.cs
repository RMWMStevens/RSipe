using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// The theme choice on this device, kept by js/app.js: <see cref="SameAsDevice"/>, <see cref="Light"/>
/// or <see cref="Dark"/>. js/app.js applies it before the first paint; the Settings page reads and
/// changes it here.
/// </summary>
/// <remarks>
/// Through <c>[JSImport]</c>, as <see cref="BrowserStorage"/>: the strings pass as they are, without JSON.
/// </remarks>
internal static partial class BrowserTheme
{
    public const string SameAsDevice = "system";
    public const string Light = "light";
    public const string Dark = "dark";

    /// <summary>Returns <see cref="SameAsDevice"/>, <see cref="Light"/> or <see cref="Dark"/>.</summary>
    [JSImport("globalThis.rsipe.theme.choice")]
    public static partial string Choice();

    /// <summary>Returns what Same as device gives now: <see cref="Light"/> or <see cref="Dark"/>.</summary>
    [JSImport("globalThis.rsipe.theme.device")]
    public static partial string Device();

    /// <summary>Applies the choice at once and keeps it on this device.</summary>
    [JSImport("globalThis.rsipe.theme.choose")]
    public static partial void Choose(string choice);
}

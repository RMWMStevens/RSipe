using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// The theme and style choices on this device, kept by js/app.js: the theme (<see cref="SameAsDevice"/>,
/// <see cref="Light"/> or <see cref="Dark"/>), the look, the accent colour, the text size and the navigation
/// (<see cref="BottomBar"/> or <see cref="TopBar"/>). js/app.js applies them before the first paint; the Settings
/// page reads and changes them here.
/// </summary>
/// <remarks>
/// Through <c>[JSImport]</c>, as <see cref="BrowserStorage"/>: the strings pass as they are, without JSON.
/// </remarks>
internal static partial class BrowserTheme
{
    public const string SameAsDevice = "system";
    public const string Light = "light";
    public const string Dark = "dark";

    public const string Calm = "calm";
    public const string Ink = "ink";

    public const string NormalText = "normal";
    public const string LargeText = "large";
    public const string LargerText = "larger";

    public const string BottomBar = "bottom";
    public const string TopBar = "top";

    /// <summary>The accent colours a look offers, its own first: the same lists as in js/app.js.</summary>
    public static IReadOnlyList<string> Accents(string look) => look == Ink ? InkAccents : CalmAccents;

    private static readonly string[] CalmAccents = ["blue", "green", "plum", "graphite"];
    private static readonly string[] InkAccents = ["yellow", "blue", "green", "plum"];

    /// <summary>Returns <see cref="SameAsDevice"/>, <see cref="Light"/> or <see cref="Dark"/>.</summary>
    [JSImport("globalThis.rsipe.theme.choice")]
    public static partial string Choice();

    /// <summary>Returns what Device gives now: <see cref="Light"/> or <see cref="Dark"/>.</summary>
    [JSImport("globalThis.rsipe.theme.device")]
    public static partial string Device();

    /// <summary>Applies the choice at once and keeps it on this device.</summary>
    [JSImport("globalThis.rsipe.theme.choose")]
    public static partial void Choose(string choice);

    /// <summary>Returns <see cref="Calm"/> or <see cref="Ink"/>.</summary>
    [JSImport("globalThis.rsipe.theme.look")]
    public static partial string Look();

    /// <summary>Applies the look at once and keeps it on this device.</summary>
    [JSImport("globalThis.rsipe.theme.chooseLook")]
    public static partial void ChooseLook(string look);

    /// <summary>Returns the accent the look shows: the kept one when the look offers it, else the look's own.</summary>
    [JSImport("globalThis.rsipe.theme.accent")]
    public static partial string Accent();

    /// <summary>Applies the accent at once and keeps it on this device.</summary>
    [JSImport("globalThis.rsipe.theme.chooseAccent")]
    public static partial void ChooseAccent(string accent);

    /// <summary>Returns <see cref="NormalText"/>, <see cref="LargeText"/> or <see cref="LargerText"/>.</summary>
    [JSImport("globalThis.rsipe.theme.textSize")]
    public static partial string TextSize();

    /// <summary>Applies the text size at once and keeps it on this device.</summary>
    [JSImport("globalThis.rsipe.theme.chooseTextSize")]
    public static partial void ChooseTextSize(string size);

    /// <summary>Returns <see cref="BottomBar"/> or <see cref="TopBar"/>: the pick, also in a wide window.</summary>
    [JSImport("globalThis.rsipe.theme.navigation")]
    public static partial string Navigation();

    /// <summary>Applies the navigation at once and keeps it on this device.</summary>
    [JSImport("globalThis.rsipe.theme.chooseNavigation")]
    public static partial void ChooseNavigation(string navigation);
}

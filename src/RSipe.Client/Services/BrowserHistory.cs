using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// The browser's history. Close in cooking mode goes one step back when the cook came from the recipe
/// page, so that page is in the history once and the phone's Back button leaves cooking mode for it.
/// Through <c>[JSImport]</c>, as <see cref="StartTimeStore"/> reads the clock.
/// </summary>
internal static partial class BrowserHistory
{
    /// <summary>The same as the browser's Back button.</summary>
    [JSImport("globalThis.history.back")]
    public static partial void Back();
}

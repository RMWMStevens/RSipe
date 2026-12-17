using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// The browser's history. Close in cooking mode goes back when the cook came from the recipe page (two entries
/// from "All steps"), so that page is in the history once and the phone's Back button leaves cooking mode for it.
/// An open popup menu that closes without Back takes its history entry off the same way (<c>PopupHistory</c>).
/// Through <c>[JSImport]</c>, as <see cref="StartTimeStore"/> reads the clock.
/// </summary>
internal static partial class BrowserHistory
{
    /// <summary>The same as the browser's Back button.</summary>
    [JSImport("globalThis.history.back")]
    public static partial void Back();

    /// <summary>The same as <c>history.go(delta)</c>: a negative number goes back that many entries.</summary>
    [JSImport("globalThis.history.go")]
    public static partial void Go(int delta);

    /// <summary>
    /// The address of the history entry before this one, without its <c>#fragment</c>, or null when this page did not make
    /// it (after a reload or a start). js/app.js keeps these addresses (<see cref="NavigationHistory"/>).
    /// </summary>
    [JSImport("globalThis.rsipe.history.previous")]
    public static partial string? Previous();
}

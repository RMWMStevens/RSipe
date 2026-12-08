using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// Printing and the tab's title, through js/app.js. The recipe page uses both: the Print button opens
/// the browser's print dialog, and the title names the PDF that "Save as PDF" makes.
/// </summary>
/// <remarks>
/// Through <c>[JSImport]</c>, as <see cref="BrowserStorage"/>. js/app.js is loaded already, so printing
/// adds no script to the start (docs/fast-start.md, rule 7); nothing here runs before a tap or the
/// recipe's load.
/// </remarks>
internal static partial class BrowserPrint
{
    /// <summary>The tab's title when no recipe is open.</summary>
    public const string AppTitle = "RSipe";

    /// <summary>
    /// Opens the print dialog. Returns <see langword="false"/> when the browser is an iPhone or iPad
    /// Home Screen app that ignores printing (iOS 27), so the page can say so; otherwise <see langword="true"/>.
    /// </summary>
    [JSImport("globalThis.rsipe.print.start")]
    public static partial Task<bool> StartAsync();

    /// <summary>Sets the tab's title, which "Save as PDF" suggests as the file name.</summary>
    [JSImport("globalThis.rsipe.print.setTitle")]
    public static partial void SetTitle(string title);
}

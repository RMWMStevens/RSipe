using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// Printing and the tab's title, through js/app.js. The Print row of the recipe page's More menu opens the browser's
/// print dialog. <c>Layout/FocusAfterStart.razor</c> names the tab on each page, and the recipe page names it after
/// its recipe, which names the PDF that "Save as PDF" makes.
/// </summary>
/// <remarks>
/// Through <c>[JSImport]</c>, as <see cref="BrowserStorage"/>. js/app.js is loaded already, so this adds no request
/// to the start.
/// </remarks>
internal static partial class BrowserPrint
{
    /// <summary>
    /// Opens the print dialog. Returns <see langword="false"/> when the browser is an iPhone or iPad
    /// Home Screen app that ignores printing (iOS 27), so the page can say so; otherwise <see langword="true"/>.
    /// </summary>
    [JSImport("globalThis.rsipe.print.start")]
    public static partial Task<bool> StartAsync();

    /// <summary>
    /// Sets the tab's title, which "Save as PDF" suggests as the file name. <see langword="null"/> puts the
    /// title of index.html back.
    /// </summary>
    [JSImport("globalThis.rsipe.print.setTitle")]
    public static partial void SetTitle(string? title);
}

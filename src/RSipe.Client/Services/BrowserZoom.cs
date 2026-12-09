using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// Whether the cook has pinched the page larger, through js/app.js. A sideways drag then moves the zoomed
/// view, so cooking mode must not read it as a swipe to the next step (WCAG 1.4.4: zoom must stay usable).
/// Through <c>[JSImport]</c>, as <see cref="BrowserStorage"/>.
/// </summary>
internal static partial class BrowserZoom
{
    /// <summary>Returns <see langword="true"/> when the page is zoomed in.</summary>
    [JSImport("globalThis.rsipe.zoomedIn")]
    public static partial bool IsZoomedIn();
}

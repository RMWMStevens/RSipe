using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>The keyboard focus of a whole page, through js/app.js.</summary>
/// <remarks>Through <c>[JSImport]</c>, as <see cref="BrowserStorage"/>: it runs at the start.</remarks>
internal static partial class PageFocus
{
    /// <summary>
    /// Puts the focus on the page's title, also one drawn later, until the first key or tap.
    /// </summary>
    [JSImport("globalThis.rsipe.pageFocus.open")]
    public static partial void Open();

    /// <summary>As <see cref="Open"/>, but only when nothing has the focus.</summary>
    [JSImport("globalThis.rsipe.pageFocus.openIfLost")]
    public static partial void OpenIfLost();

    /// <summary>Puts the focus on the first field that is marked wrong, or else on the first error message.</summary>
    /// <param name="within">A selector for the form that was refused, where a page can have more than one open.</param>
    [JSImport("globalThis.rsipe.pageFocus.firstInvalid")]
    public static partial void FirstInvalid(string? within = null);
}

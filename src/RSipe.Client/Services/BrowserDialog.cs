using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// What the share panel and the delete dialog need from the browser to open and close a modal dialog, through js/app.js
/// (<c>rsipe.dialog</c>).
/// </summary>
/// <remarks>
/// Through <c>[JSImport]</c>, as <see cref="BrowserPrint"/>: js/app.js is loaded already, so a dialog
/// adds nothing to the start. Nothing here runs before the first render.
/// </remarks>
internal static partial class BrowserDialog
{
    /// <summary>Opens the dialog with this id as a modal: the page behind it is inert, Tab stays inside, Escape closes it.</summary>
    [JSImport("globalThis.rsipe.dialog.show")]
    public static partial void Show(string id);

    /// <summary>Closes the dialog with this id; the browser puts the focus back on the button that opened it.</summary>
    [JSImport("globalThis.rsipe.dialog.close")]
    public static partial void Close(string id);
}

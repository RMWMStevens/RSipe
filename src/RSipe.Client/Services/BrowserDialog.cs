using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// What the app's dialogs need from the browser to open and close a modal dialog, through js/app.js
/// (<c>rsipe.dialog</c>).
/// </summary>
/// <remarks>
/// Through <c>[JSImport]</c>, as <see cref="BrowserPrint"/>: js/app.js is loaded already, so a dialog
/// adds nothing to the start. Nothing here runs before the first render.
/// </remarks>
internal static partial class BrowserDialog
{
    /// <summary>Closes the dialog with this id; the browser puts the focus back on the button that opened it.</summary>
    [JSImport("globalThis.rsipe.dialog.close")]
    public static partial void Close(string id);

    /// <summary>
    /// Opens a sheet (Components/Sheet.razor) as a modal. The focus goes to the sheet, so a phone shows no keyboard yet; with a
    /// mouse it goes to the field marked <c>data-sheet-focus</c>. A button marked <c>autofocus</c> keeps the focus.
    /// </summary>
    [JSImport("globalThis.rsipe.dialog.sheet")]
    public static partial void ShowSheet(string id);

    /// <summary>True when the offline gate closed this sheet and will open it again.</summary>
    [JSImport("globalThis.rsipe.dialog.gated")]
    public static partial bool IsGated(string id);
}

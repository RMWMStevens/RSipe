using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// What the share panel, the delete dialog and the shopping list need from the browser, through js/app.js: the modal dialog,
/// the clipboard, and the phone's share sheet.
/// </summary>
/// <remarks>
/// Through <c>[JSImport]</c>, as <see cref="BrowserPrint"/>: js/app.js is loaded already, so the panel
/// adds nothing to the start. Nothing here runs before the first render.
/// </remarks>
internal static partial class BrowserShare
{
    /// <summary>Opens the dialog with this id as a modal: the page behind it is inert, Tab stays inside, Escape closes it.</summary>
    [JSImport("globalThis.rsipe.dialog.show")]
    public static partial void ShowDialog(string id);

    /// <summary>Closes the dialog with this id; the browser puts the focus back on the button that opened it.</summary>
    [JSImport("globalThis.rsipe.dialog.close")]
    public static partial void CloseDialog(string id);

    /// <summary>Returns <see langword="true"/> when the browser has the Web Share API (the phone's share sheet).</summary>
    [JSImport("globalThis.rsipe.share.canShare")]
    public static partial bool CanShare();

    /// <summary>
    /// Opens the share sheet for a link. Returns <see langword="false"/> when it could not open; closing
    /// it without choosing is not a failure.
    /// </summary>
    [JSImport("globalThis.rsipe.share.send")]
    public static partial Task<bool> SendAsync(string title, string url);

    /// <summary>Opens the share sheet for text, as <see cref="SendAsync"/> does for a link.</summary>
    [JSImport("globalThis.rsipe.share.sendText")]
    public static partial Task<bool> SendTextAsync(string title, string text);

    /// <summary>
    /// Copies text to the clipboard. Returns <see langword="false"/> when the browser refuses; the field
    /// with id <paramref name="selectId"/> is then selected, when it is in the page, so the person can copy by hand.
    /// </summary>
    [JSImport("globalThis.rsipe.share.copy")]
    public static partial Task<bool> CopyAsync(string text, string selectId);

    /// <summary>Selects the text of the field with this id, so the person can copy it by hand.</summary>
    [JSImport("globalThis.rsipe.share.select")]
    public static partial void Select(string id);
}

using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// The browser's history. Close in cooking mode goes back when the cook came from the recipe page (two entries
/// from "All steps"), so that page is in the history once and the phone's Back button leaves cooking mode for it.
/// An open popup menu that closes without Back takes its history entry off the same way (<c>PopupHistory</c>).
/// A back button goes back when the entry before is its target (<see cref="NavigationHistory"/>).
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
    /// The address of the history entry before this one, without its <c>#fragment</c>, or null for the first entry of a
    /// window and for an entry this script did not make. js/app.js keeps it in each entry's state, so it survives a
    /// reload (<see cref="NavigationHistory"/>).
    /// </summary>
    [JSImport("globalThis.rsipe.history.previous")]
    public static partial string? Previous();

    /// <summary>
    /// Goes back to the start screen, over every entry above it. False when no entry is above it, so the caller shows the
    /// start screen itself.
    /// </summary>
    [JSImport("globalThis.rsipe.history.toHome")]
    public static partial bool ToHome();

    /// <summary>
    /// The same without Blazor drawing anything for the move, before a push to one of the main places. False while another
    /// move is on its way: the caller then does nothing.
    /// </summary>
    [JSImport("globalThis.rsipe.history.leaveForPlace")]
    public static partial Task<bool> LeaveForPlaceAsync();

    /// <summary>
    /// How many entries the editor visit this entry belongs to has, up to and including this one (the first is 1), or 0 when
    /// this is not an editor entry that <c>js/app.js</c> made (<see cref="NavigationHistory.LeaveEditorAsync"/>).
    /// </summary>
    [JSImport("globalThis.rsipe.history.editorDepth")]
    public static partial int EditorDepth();

    /// <summary>The address, without its <c>#fragment</c>, of the entry before the first entry of this editor visit, or null when it is not known.</summary>
    [JSImport("globalThis.rsipe.history.editorBefore")]
    public static partial string? EditorBefore();

    /// <summary>
    /// The same as <see cref="Go"/>, done once the browser has made the move and the page has started to show that entry.
    /// Returns false (and the script warns in the console) when no move came within a second.
    /// </summary>
    [JSImport("globalThis.rsipe.history.goAndWait")]
    public static partial Task<bool> GoAndWaitAsync(int delta);

    /// <summary>
    /// The state the current history entry was pushed with (Blazor's <c>HistoryEntryState</c>), or null. After a reload
    /// Blazor starts with no state until the first move, so this is the only way to know the entry that is there
    /// (<see cref="CookingHistory"/>).
    /// </summary>
    [JSImport("globalThis.rsipe.history.entryState")]
    public static partial string? EntryState();
}

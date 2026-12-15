using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Scanning;

/// <summary>
/// js/barcode.js: the camera and the reading of a code from its pictures. The module loads when the scanner opens, with
/// <see cref="JSHost.ImportAsync"/>, so a start on another page loads nothing of it (docs/fast-start.md, rule 7). Calls go
/// through <c>[JSImport]</c>, as <c>PhotoScript</c> does.
/// </summary>
internal static partial class BarcodeScript
{
    private const string Module = "Barcode";

    private static Task? _import;

    /// <summary>Loads the module, once. A failed load stays failed until the app restarts.</summary>
    public static Task LoadAsync() =>
        // The path is relative to _framework/, where dotnet.js is.
        _import ??= OperatingSystem.IsBrowser()
            ? JSHost.ImportAsync(Module, "../js/barcode.js")
            : Task.FromException(new PlatformNotSupportedException("The barcode script needs a browser."));

    /// <summary>True when the browser has a connection: scanning, and the lookup after it, need one.</summary>
    [JSImport("online", Module)]
    public static partial bool Online();

    /// <summary>
    /// Starts the camera in the video element with this id and gets the reader ready; the reader's files load now when the browser
    /// has no reader of its own. Returns "ok", or why not: "offline", "insecure", "denied", "none" or "failed".
    /// </summary>
    [JSImport("start", Module)]
    public static partial Task<string> StartAsync(string videoId);

    /// <summary>Waits for the next code in front of the camera. Returns its digits, or an empty text when the scanner was stopped first.</summary>
    [JSImport("next", Module)]
    public static partial Task<string> NextAsync();

    /// <summary>Frees the camera and ends a wait for a code.</summary>
    [JSImport("stop", Module)]
    public static partial void Stop();
}

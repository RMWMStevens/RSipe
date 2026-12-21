using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// js/photo.js: turns a picked file into the two JPEGs the server takes, and sends them; the photo import sends
/// one to three JPEGs of one recipe. The module loads when page 1 of the editor opens or a photo import starts, with
/// <see cref="JSHost.ImportAsync"/>, so a start on another page loads nothing of it (docs/fast-start.md, rule 7). Calls go through <c>[JSImport]</c>, as
/// <see cref="StepTimerScript"/> does. The bytes stay in the browser: .NET holds a handle.
/// </summary>
internal static partial class PhotoScript
{
    private const string Module = "Photo";

    private static Task? _import;

    /// <summary>Loads the module, once. A failed load stays failed until the app restarts.</summary>
    public static Task LoadAsync() =>
        // The path is relative to _framework/, where dotnet.js is.
        _import ??= OperatingSystem.IsBrowser()
            ? JSHost.ImportAsync(Module, "../js/photo.js")
            : Task.FromException(new PlatformNotSupportedException("The photo script needs a browser."));

    /// <summary>
    /// Reads the file picked in the input with this id and makes both versions. Returns an empty text
    /// when there is no file, "!" when the browser can't read it; else the handle, the address of the
    /// preview, and the large version's width and height, separated by tabs.
    /// </summary>
    [JSImport("prepare", Module)]
    public static partial Task<string> PrepareAsync(string inputId);

    /// <summary>Forgets a prepared photo and frees its preview.</summary>
    [JSImport("release", Module)]
    public static partial void Release(string handle);

    /// <summary>
    /// Sends a prepared photo to the address with PUT. Returns the status code and the answer's text,
    /// separated by a tab; the status is 0 when there was no answer.
    /// </summary>
    [JSImport("upload", Module)]
    public static partial Task<string> UploadAsync(string handle, string url);

    /// <summary>
    /// The photo import: shrinks the one to three files picked in the input with this id to one JPEG each and sends them to the
    /// address with POST, as one body. Returns an empty text when there is no file, "+" when more than three are picked and "!" when
    /// the browser can't read one; else the status code (0 when there was no answer), the <c>Retry-After</c> text and the answer's
    /// text, separated by tabs. Nothing is kept in the browser.
    /// </summary>
    [JSImport("importPhoto", Module)]
    public static partial Task<string> ImportPhotoAsync(string inputId, string url);
}

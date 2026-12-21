using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// js/photo.js: turns a picked file into the two JPEGs the server takes, and sends them; the photo import sends
/// one to three JPEGs of one recipe. The module loads when page 1 of the editor opens or the member picks the first
/// photo of an import. It loads with <see cref="JSHost.ImportAsync"/>, so a start on another page loads nothing of it
/// (docs/fast-start.md, rule 7). Calls go through <c>[JSImport]</c>, as <see cref="StepTimerScript"/> does. The bytes stay in the browser: .NET holds a handle.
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
    /// The photo import, one page at a time: keeps the files picked in the input with this id, up to <paramref name="room"/>
    /// more, each with a preview address, and clears the input. Returns the first line "over" when the pick held more files
    /// than the room left, else "ok", then one line per kept file: its handle and preview address, separated by a tab.
    /// </summary>
    [JSImport("addImportPhotos", Module)]
    public static partial Task<string> AddImportPhotosAsync(string inputId, int room);

    /// <summary>Forgets one picked page of the import and frees its preview.</summary>
    [JSImport("removeImportPhoto", Module)]
    public static partial void RemoveImportPhoto(string handle);

    /// <summary>
    /// The photo import: shrinks the kept pages, in the order of the handles (comma-separated), to one JPEG each and sends
    /// them to the address with POST, as one body, with the picked language as the X-RSipe-Language header when it is not
    /// null. Returns an empty text when there is no page, "+" when there are more than three and "!" when the browser can't
    /// read one; else the status code (0 when there was no answer), the <c>Retry-After</c> text and the answer's text,
    /// separated by tabs. The pages stay kept, so a failed send can be tried again.
    /// </summary>
    [JSImport("sendImportPhotos", Module)]
    public static partial Task<string> SendImportPhotosAsync(string url, string? language, string handles);
}

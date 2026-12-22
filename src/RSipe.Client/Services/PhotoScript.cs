using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// js/photo.js: turns a picked file into the two JPEGs the server takes, and sends them; the photo import sends
/// one to three JPEGs of one recipe. The module loads when page 1 of the editor opens, the member picks the first
/// photo of an import, or a kept photo is shown, sent or deleted. It loads with <see cref="JSHost.ImportAsync"/>, so a
/// start with no kept photo loads nothing of it (docs/fast-start.md, rule 7). Calls go through <c>[JSImport]</c>, as <see cref="StepTimerScript"/> does. The bytes stay in the browser: .NET holds a handle.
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
    /// separated by a tab; the status is 0 when there was no answer. An empty text when the photo is not kept any more.
    /// </summary>
    [JSImport("upload", Module)]
    public static partial Task<string> UploadAsync(string handle, string url);

    /// <summary>Keeps a prepared photo on the device under the key. False when the browser refuses.</summary>
    [JSImport("keep", Module)]
    public static partial Task<bool> KeepAsync(string handle, string key);

    /// <summary>
    /// Reads a kept photo back as a prepared one: the handle and the preview address, separated by a tab, or an empty text
    /// when the device has none under the key.
    /// </summary>
    [JSImport("restore", Module)]
    public static partial Task<string> RestoreAsync(string key);

    /// <summary>Deletes the kept photo under the key, or every kept photo for an empty key.</summary>
    [JSImport("discard", Module)]
    public static partial Task DiscardAsync(string key);

    /// <summary>
    /// The photo import, one page at a time: keeps the files picked in the input with this id, up to <paramref name="room"/>
    /// more, each with a preview address, and clears the input. Returns the first line "over" when the pick held more files
    /// than the room left, else "ok", then one line per kept file: its handle and preview address, separated by a tab.
    /// </summary>
    [JSImport("addImportPhotos", Module)]
    public static partial string AddImportPhotos(string inputId, int room);

    /// <summary>Forgets one picked page of the import and frees its preview.</summary>
    [JSImport("removeImportPhoto", Module)]
    public static partial void RemoveImportPhoto(string handle);

    /// <summary>
    /// The photo import: shrinks the kept pages, in the order of the handles (comma-separated), to one JPEG each and sends
    /// them to the address with POST, as one body, with the picked language as the X-RSipe-Language header when it is not
    /// null. Returns "!" when the browser can't read a page; else the status code (0 when there was no answer), the
    /// <c>Retry-After</c> text and the answer's text, separated by tabs. The pages stay kept, so a failed send can be tried again.
    /// </summary>
    [JSImport("sendImportPhotos", Module)]
    public static partial Task<string> SendImportPhotosAsync(string url, string? language, string handles);
}

using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// Where the offline recipe copies are kept: texts under a recipe id, and the photo files under their API path. One implementation
/// reads and writes the browser; tests use their own.
/// </summary>
public interface IRecipeCopyBackend
{
    /// <summary>
    /// One line per copy: the id, the version, 1 when the copy holds a translation, the format of its text, the names of the dish
    /// and box photo (empty for none), and the content stamp, separated by tabs.
    /// </summary>
    Task<string> ListAsync();

    /// <summary>The text of a copy of this format, or <see langword="null"/> when there is none or the copy has another format.</summary>
    Task<string?> GetAsync(int id, int format);

    /// <summary>Keeps a copy, in place of an older one. A copy is whole or not there: a write that fails leaves nothing of it.</summary>
    Task PutAsync(int id, int version, bool translated, int format, string dishPhoto, string boxPhoto, int contentStamp, string json);

    Task RemoveAsync(int id);

    /// <summary>Deletes every copy.</summary>
    Task ClearAsync();

    /// <summary>Deletes every kept photo.</summary>
    Task ClearPhotosAsync();

    /// <summary>The paths of the kept photos, one per line.</summary>
    Task<string> ListPhotosAsync();

    /// <summary>
    /// Fetches the photo from the API and keeps it under its path. Returns the call's HTTP status (only a 200 is kept), or 0 when the
    /// call could not be made. Throws when the browser refuses to store the photo.
    /// </summary>
    Task<int> KeepPhotoAsync(string path);

    Task RemovePhotoAsync(string path);

    /// <summary>Sends an error report to the API for a failure the store handles itself.</summary>
    void Report(string message, string? stack);
}

/// <summary>
/// The offline recipe copies in the browser's IndexedDB, and their photos in its Cache API, through js/copies.js. The module loads on first use with
/// <see cref="JSHost.ImportAsync"/>: after a fresh list, a failed recipe call, a recipe read while the API is unreachable, or the end of a session, never before the first render
/// (docs/fast-start.md, rule 7).
/// Calls go through <c>[JSImport]</c>, as <see cref="PhotoScript"/> does.
/// </summary>
public sealed partial class BrowserRecipeCopies : IRecipeCopyBackend
{
    private const string Module = "RecipeCopies";

    private static Task? _import;

    public async Task<string> ListAsync()
    {
        await LoadAsync();
        return await List();
    }

    public async Task<string?> GetAsync(int id, int format)
    {
        await LoadAsync();
        return await Get(id, format);
    }

    public async Task PutAsync(int id, int version, bool translated, int format, string dishPhoto, string boxPhoto, int contentStamp, string json)
    {
        await LoadAsync();
        await Put(id, version, translated, format, dishPhoto, boxPhoto, contentStamp, json);
    }

    public async Task RemoveAsync(int id)
    {
        await LoadAsync();
        await Remove(id);
    }

    public async Task ClearAsync()
    {
        await LoadAsync();
        await Clear();
    }

    public async Task ClearPhotosAsync()
    {
        await LoadAsync();
        await ClearPhotos();
    }

    public async Task<string> ListPhotosAsync()
    {
        await LoadAsync();
        return await ListPhotos();
    }

    public async Task<int> KeepPhotoAsync(string path)
    {
        await LoadAsync();
        return await KeepPhoto(path);
    }

    public async Task RemovePhotoAsync(string path)
    {
        await LoadAsync();
        await RemovePhoto(path);
    }

    public void Report(string message, string? stack) => ClientErrorLogger.ReportHandled(message, stack);

    // Loads the module, once. A failed load stays failed until the app restarts. The path is relative to _framework/, where dotnet.js is.
    private static Task LoadAsync() =>
        _import ??= OperatingSystem.IsBrowser()
            ? JSHost.ImportAsync(Module, "../js/copies.js")
            : Task.FromException(new PlatformNotSupportedException("The recipe copies need a browser."));

    [JSImport("list", Module)]
    private static partial Task<string> List();

    [JSImport("get", Module)]
    private static partial Task<string?> Get(int id, int format);

    [JSImport("put", Module)]
    private static partial Task Put(int id, int version, bool translated, int format, string dish, string box, int contentStamp, string json);

    [JSImport("remove", Module)]
    private static partial Task Remove(int id);

    [JSImport("clear", Module)]
    private static partial Task Clear();

    [JSImport("clearPhotos", Module)]
    private static partial Task ClearPhotos();

    [JSImport("listPhotos", Module)]
    private static partial Task<string> ListPhotos();

    [JSImport("keepPhoto", Module)]
    private static partial Task<int> KeepPhoto(string path);

    [JSImport("removePhoto", Module)]
    private static partial Task RemovePhoto(string path);
}

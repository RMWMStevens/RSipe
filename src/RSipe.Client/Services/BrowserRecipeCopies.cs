using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>Where the offline recipe copies are kept: texts under a recipe id. One implementation reads and writes the browser; tests use their own.</summary>
public interface IRecipeCopyBackend
{
    /// <summary>One line per copy: the id, the version, 1 when the copy holds a translation, and the format of its text, separated by tabs.</summary>
    Task<string> ListAsync();

    /// <summary>The text of a copy, or <see langword="null"/> when there is none.</summary>
    Task<string?> GetAsync(int id);

    /// <summary>Keeps a copy, in place of an older one. A copy is whole or not there: a write that fails leaves nothing of it.</summary>
    Task PutAsync(int id, int version, bool translated, int format, string json);

    Task RemoveAsync(int id);

    Task ClearAsync();

    /// <summary>Sends an error report to the API for a failure the store handles itself.</summary>
    void Report(string message, string? stack);
}

/// <summary>
/// The offline recipe copies in the browser's IndexedDB, through js/copies.js. The module loads on first use with
/// <see cref="JSHost.ImportAsync"/>: after a fresh list, a failed recipe call, or the end of a session, never before the first render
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

    public async Task<string?> GetAsync(int id)
    {
        await LoadAsync();
        return await Get(id);
    }

    public async Task PutAsync(int id, int version, bool translated, int format, string json)
    {
        await LoadAsync();
        await Put(id, version, translated, format, json);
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

    public void Report(string message, string? stack) => ClientErrorLogger.ReportHandled(message, stack);

    // Loads the module, once. A failed load stays failed until the app restarts. The path is relative to _framework/, where dotnet.js is.
    private static Task LoadAsync() =>
        _import ??= OperatingSystem.IsBrowser()
            ? JSHost.ImportAsync(Module, "../js/copies.js")
            : Task.FromException(new PlatformNotSupportedException("The recipe copies need a browser."));

    [JSImport("list", Module)]
    private static partial Task<string> List();

    [JSImport("get", Module)]
    private static partial Task<string?> Get(int id);

    [JSImport("put", Module)]
    private static partial Task Put(int id, int version, bool translated, int format, string json);

    [JSImport("remove", Module)]
    private static partial Task Remove(int id);

    [JSImport("clear", Module)]
    private static partial Task Clear();
}

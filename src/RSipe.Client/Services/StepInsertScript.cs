using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// js/step-insert.js: puts a name into the step field where the author was typing. The module loads
/// when page 3 of the editor opens, with <see cref="JSHost.ImportAsync"/>, so a start on another page
/// loads nothing of it (docs/fast-start.md, rule 7). Calls go through <c>[JSImport]</c>, as
/// <see cref="StepTimerScript"/> does.
/// </summary>
internal static partial class StepInsertScript
{
    private const string Module = "StepInsert";

    private static Task? _import;

    /// <summary>Loads the module, once. A failed load stays failed until the app restarts.</summary>
    public static Task LoadAsync() =>
        // The path is relative to _framework/, where dotnet.js is.
        _import ??= OperatingSystem.IsBrowser()
            ? JSHost.ImportAsync(Module, "../js/step-insert.js")
            : Task.FromException(new PlatformNotSupportedException("The step insert script needs a browser."));

    /// <summary>Starts tracking which step field has the focus.</summary>
    [JSImport("init", Module)]
    public static partial void Init();

    /// <summary>Stops tracking, when page 3 closes.</summary>
    [JSImport("dispose", Module)]
    public static partial void Stop();

    /// <summary>
    /// Puts <paramref name="name"/> into the step field that last had the focus, at its cursor; else at
    /// the end of the field with the id <paramref name="fallbackId"/>. Returns "ok", "none" when there is
    /// no field to put it in, or "full" when the field has no room for it.
    /// </summary>
    [JSImport("insertAtCursor", Module)]
    public static partial string Insert(string name, string fallbackId);
}

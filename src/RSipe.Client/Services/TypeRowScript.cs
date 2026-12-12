using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// js/type-row.js: how many recipe types fit on the first line of the type picker. The module loads
/// when a picker shows, with <see cref="JSHost.ImportAsync"/>, so a start that shows no picker loads
/// nothing of it (docs/fast-start.md, rule 7). Calls go through <c>[JSImport]</c>, as
/// <see cref="StepInsertScript"/> does.
/// </summary>
internal static partial class TypeRowScript
{
    private const string Module = "TypeRow";

    private static Task? _import;

    /// <summary>Loads the module, once. A failed load stays failed until the app restarts.</summary>
    public static Task LoadAsync() =>
        // The path is relative to _framework/, where dotnet.js is.
        _import ??= OperatingSystem.IsBrowser()
            ? JSHost.ImportAsync(Module, "../js/type-row.js")
            : Task.FromException(new PlatformNotSupportedException("The type row script needs a browser."));

    /// <summary>
    /// Starts watching the line with the id <paramref name="rowId"/>. <paramref name="onFit"/> gets the number of
    /// chips that fit, once now and again each time that number changes. <paramref name="measureId"/> is the
    /// hidden row with a copy of each chip and the "…" button.
    /// </summary>
    [JSImport("observe", Module)]
    public static partial void Observe(string rowId, string measureId, [JSMarshalAs<JSType.Function<JSType.Number>>] Action<int> onFit);

    /// <summary>Measures again, after the chips changed.</summary>
    [JSImport("measure", Module)]
    public static partial void Measure();

    /// <summary>Stops watching, when the picker closes.</summary>
    [JSImport("stop", Module)]
    public static partial void Stop();
}

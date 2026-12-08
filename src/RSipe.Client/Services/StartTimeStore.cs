using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using RSipe.Lib;

namespace RSipe.Client.Services;

/// <summary>
/// Keeps the start times of the last <see cref="Kept"/> app starts on the device. A start time is
/// the time from navigation start to Blazor's first render, on whichever page the app starts.
/// </summary>
public sealed partial class StartTimeStore(BrowserStorage storage)
{
    public const int Kept = 5;

    private const string StorageKey = "rsipe.startTimes";

    /// <summary>
    /// The start time of this app start in milliseconds, once <see cref="RecordOnce"/> ran.
    /// </summary>
    public double? ThisStart { get; private set; }

    /// <summary>
    /// Records the time since navigation start, once per app start. Returns <see langword="true"/>
    /// when this call recorded it.
    /// </summary>
    public bool RecordOnce()
    {
        if (ThisStart is not null)
            return false;

        ThisStart = Now();
        // For the tools that measure a start (tools/measure-start, tools/record-aot-profile): they read
        // it from <html data-start-time>, on whichever page the app starts.
        MarkStart(ThisStart.Value);
        var startTimes = Load().Append(ThisStart.Value).TakeLast(Kept).ToArray();
        storage.Set(StorageKey, JsonSerializer.Serialize(startTimes, RSipeJsonContext.Default.DoubleArray));
        return true;
    }

    /// <summary>
    /// Returns the stored start times, oldest first. Unreadable data counts as none.
    /// </summary>
    public IReadOnlyList<double> Load()
    {
        var json = storage.Get(StorageKey);
        if (json is null)
            return [];

        try
        {
            return JsonSerializer.Deserialize(json, RSipeJsonContext.Default.DoubleArray) ?? [];
        }
        catch (JsonException)
        {
            return [];
        }
    }

    // [JSImport], not IJSRuntime: the JSON work of IJSRuntime would count as part of the start.
    [JSImport("globalThis.performance.now")]
    private static partial double Now();

    [JSImport("globalThis.rsipe.markStart")]
    private static partial void MarkStart(double milliseconds);
}

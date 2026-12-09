using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>
/// Reads and writes <c>localStorage</c> through js/app.js. The calls are synchronous, so a page can
/// read cached data before its first render. When the browser blocks storage (private mode, full),
/// reads return <see langword="null"/> and writes do nothing.
/// </summary>
/// <remarks>
/// <c>[JSImport]</c> passes the strings as they are. <c>IJSRuntime</c> turns them into JSON, and the
/// first call with an argument type it has not seen builds the JSON metadata for that type first,
/// which takes tens of milliseconds on a phone. These calls run before the first render.
/// </remarks>
public partial class BrowserStorage
{
    // Virtual only so a test can replace the browser.
    public virtual string? Get(string key) => GetItem(key);

    public virtual void Set(string key, string value) => SetItem(key, value);

    [JSImport("globalThis.rsipe.storage.get")]
    private static partial string? GetItem(string key);

    [JSImport("globalThis.rsipe.storage.set")]
    private static partial void SetItem(string key, string value);
}

using Microsoft.JSInterop;

namespace RSipe.Client.Services;

/// <summary>
/// Reads and writes <c>localStorage</c> through js/app.js. The calls are synchronous, so a page can
/// read cached data before its first render. When the browser blocks storage (private mode, full),
/// reads return <see langword="null"/> and writes do nothing.
/// </summary>
public sealed class BrowserStorage(IJSRuntime js)
{
    private readonly IJSInProcessRuntime _js = (IJSInProcessRuntime)js;

    public string? Get(string key) => _js.Invoke<string?>("rsipe.storage.get", key);

    public void Set(string key, string value) => _js.InvokeVoid("rsipe.storage.set", key, value);
}

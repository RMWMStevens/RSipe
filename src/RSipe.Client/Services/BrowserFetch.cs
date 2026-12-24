using System.Runtime.InteropServices.JavaScript;

namespace RSipe.Client.Services;

/// <summary>The browser's <c>fetch</c>, through <c>rsipe.api</c> in js/app.js, which every start loads already.</summary>
public sealed partial class BrowserFetch : IBrowserFetch
{
    private int _calls;

    public async Task<string> SendAsync(string method, string path, string? json, CancellationToken cancel)
    {
        var call = ++_calls;
        var sent = Send(call, method, path, json);
        using var stop = cancel.Register(() => Stop(call));
        try
        {
            return await sent;
        }
        catch (JSException exception)
        {
            // A stopped fetch fails too.
            cancel.ThrowIfCancellationRequested();
            throw new NoAnswerException(exception);
        }
    }

    [JSImport("globalThis.rsipe.api.send")]
    private static partial Task<string> Send(int call, string method, string path, string? json);

    [JSImport("globalThis.rsipe.api.stop")]
    private static partial void Stop(int call);
}

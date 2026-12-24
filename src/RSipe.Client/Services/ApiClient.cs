using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace RSipe.Client.Services;

/// <summary>
/// Sends the client's API calls over the browser's <c>fetch</c> (<see cref="IBrowserFetch"/>), because .NET's HttpClient makes
/// the first download much larger. A path is relative to the app's address. A body is sent as JSON. A call gives up after
/// <see cref="Timeout"/>, or earlier when its token is cancelled, and both stop the browser's request. A call with no answer
/// throws <see cref="NoAnswerException"/>, one that gave up <see cref="OperationCanceledException"/>. Docs: docs/features/connection.md.
/// </summary>
public sealed class ApiClient(IBrowserFetch fetch)
{
    /// <summary>Apache cuts a request at 30 s, so no call needs to wait longer, and a save that hangs gives up instead of holding the editor.</summary>
    public TimeSpan Timeout { get; init; } = TimeSpan.FromSeconds(30);

    public Task<ApiAnswer> GetAsync(string path, CancellationToken cancel = default) => SendAsync("GET", path, null, cancel);

    public Task<ApiAnswer> DeleteAsync(string path) => SendAsync("DELETE", path, null, default);

    public Task<ApiAnswer> PostAsync(string path) => SendAsync("POST", path, null, default);

    public Task<ApiAnswer> PostAsync<T>(string path, T body, JsonTypeInfo<T> type) => SendAsync("POST", path, JsonSerializer.Serialize(body, type), default);

    public Task<ApiAnswer> PutAsync(string path) => SendAsync("PUT", path, null, default);

    public Task<ApiAnswer> PutAsync<T>(string path, T body, JsonTypeInfo<T> type) => SendAsync("PUT", path, JsonSerializer.Serialize(body, type), default);

    // The limit covers the whole answer: a body that stalls after its headers gives up too.
    private async Task<ApiAnswer> SendAsync(string method, string path, string? json, CancellationToken cancel)
    {
        cancel.ThrowIfCancellationRequested();
        using var stop = CancellationTokenSource.CreateLinkedTokenSource(cancel);
        stop.CancelAfter(Timeout);
        return ApiAnswer.Parse(await fetch.SendAsync(method, path, json, stop.Token));
    }
}

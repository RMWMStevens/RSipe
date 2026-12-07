using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;
using RSipe.Lib;
using RSipe.Lib.Health;

namespace RSipe.Client.Services;

/// <summary>
/// Knows whether the API answers, one per app. It asks <see cref="HealthResponse.Path"/> at start and each time
/// the app comes back to the foreground. A network error, no answer within
/// <see cref="RequestTimeout"/>, or any answer other than a 200 with the health JSON marks the API
/// unreachable; it then asks again every <see cref="RetryInterval"/> until it gets that answer.
/// </summary>
/// <remarks>
/// When the app is down, Apache answers with an HTML page and 503, or Cloudflare with its own 502
/// page, so only a 200 with the health JSON counts as reachable.
/// </remarks>
public sealed class ApiStatus(HttpClient http, BrowserStorage storage, IJSRuntime js, ILogger<ApiStatus> logger) : IDisposable
{
    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    private const string HealthStorageKey = "rsipe.health";

    private DotNetObjectReference<ApiStatus>? _reference;
    private bool _checking;

    /// <summary>Raised when <see cref="Health"/> or <see cref="IsUnreachable"/> changes.</summary>
    public event Action? Changed;

    /// <summary>
    /// The last health answer: the one cached on the device until the API answers, then the fresh one.
    /// </summary>
    public HealthResponse? Health { get; private set; }

    public bool HealthIsFresh { get; private set; }

    public bool IsUnreachable { get; private set; }

    /// <summary>
    /// Reads the cached answer and starts the first check. Later calls do nothing.
    /// </summary>
    public void Start()
    {
        if (_reference is not null)
            return;

        Health = ReadCachedHealth();
        _reference = DotNetObjectReference.Create(this);
        ((IJSInProcessRuntime)js).InvokeVoid("rsipe.visibility.subscribe", _reference);
        _ = CheckAsync();
    }

    /// <summary>
    /// Called by js/app.js when the app comes back to the foreground.
    /// </summary>
    [JSInvokable]
    public Task OnVisibleAsync() => CheckAsync();

    public void Dispose() => _reference?.Dispose();

    // One check at a time: while the API is unreachable, the retry loop is the check.
    private async Task CheckAsync()
    {
        if (_checking)
            return;

        _checking = true;
        try
        {
            while (true)
            {
                var fresh = await TryFetchHealthAsync();
                if (fresh is not null)
                {
                    Health = fresh;
                    HealthIsFresh = true;
                    IsUnreachable = false;
                    storage.Set(HealthStorageKey, JsonSerializer.Serialize(fresh, RSipeJsonContext.Default.HealthResponse));
                    Changed?.Invoke();
                    return;
                }

                if (!IsUnreachable)
                {
                    IsUnreachable = true;
                    Changed?.Invoke();
                }

                await Task.Delay(RetryInterval);
            }
        }
        finally
        {
            _checking = false;
        }
    }

    // Returns null when the API did not give a usable answer. The checks run in the background, so
    // an unexpected error is logged (to the browser console) and counts as a failed attempt,
    // instead of ending the retry loop unseen.
    private async Task<HealthResponse?> TryFetchHealthAsync()
    {
        using var timeout = new CancellationTokenSource(RequestTimeout);
        try
        {
            using var response = await http.GetAsync(HealthResponse.Path, timeout.Token);
            if (response.StatusCode != HttpStatusCode.OK)
                return null;

            // Read as a stream, so a 200 with any other body ends in a JsonException, whatever its charset.
            await using var body = await response.Content.ReadAsStreamAsync(timeout.Token);
            return await JsonSerializer.DeserializeAsync(body, RSipeJsonContext.Default.HealthResponse, timeout.Token);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or OperationCanceledException)
        {
            return null;
        }
        catch (Exception exception)
        {
            logger.LogError(exception, "Health check of the API failed unexpectedly");
            return null;
        }
    }

    private HealthResponse? ReadCachedHealth()
    {
        var json = storage.Get(HealthStorageKey);
        if (json is null)
            return null;

        try
        {
            return JsonSerializer.Deserialize(json, RSipeJsonContext.Default.HealthResponse);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

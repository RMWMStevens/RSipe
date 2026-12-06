using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.JSInterop;
using RSipe.Lib;
using RSipe.Lib.Health;

namespace RSipe.Client.Services;

/// <summary>
/// Knows whether the API answers, one per app. It asks <c>/api/v1/health</c> at start and each time
/// the app comes back to the foreground. A network error, no answer within
/// <see cref="RequestTimeout"/>, or any status other than 200 marks the API unreachable; it then
/// asks again every <see cref="RetryInterval"/> until the answer is 200.
/// </summary>
/// <remarks>
/// When the app is down, Apache answers with an HTML page and 503, or Cloudflare with its own 502
/// page, so only a 200 counts as reachable.
/// </remarks>
public sealed class ApiStatus(HttpClient http, BrowserStorage storage, IJSRuntime js) : IDisposable
{
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);
    public static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    private const string HealthPath = "/api/v1/health";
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
                var fresh = await FetchHealthAsync();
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

    private async Task<HealthResponse?> FetchHealthAsync()
    {
        using var timeout = new CancellationTokenSource(RequestTimeout);
        try
        {
            using var response = await http.GetAsync(HealthPath, timeout.Token);
            if (response.StatusCode != HttpStatusCode.OK)
                return null;

            return await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.HealthResponse, timeout.Token);
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or OperationCanceledException)
        {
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

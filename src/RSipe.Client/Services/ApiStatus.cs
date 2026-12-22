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
/// A failed API call (a network error, a time-out or a 503 without a problem body, reported by
/// <see cref="ApiCall"/>) and the browser's own offline event mark it unreachable too, and start the same asking again.
/// </summary>
/// <remarks>
/// When the app is down, Apache answers with an HTML page and 503, or Cloudflare with its own 502
/// page, so only a 200 with the health JSON counts as reachable.
/// </remarks>
public class ApiStatus(HttpClient http, BrowserStorage storage, IJSRuntime js, ILogger<ApiStatus> logger) : IDisposable
{
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    // Only the version: the first screen shows nothing else of the answer. As plain text it needs no
    // JSON before the first render; building the JSON metadata of a type takes tens of ms on a phone.
    private const string VersionStorageKey = "rsipe.apiVersion";

    private DotNetObjectReference<ApiStatus>? _reference;
    private bool _checking;
    // Ends the wait between two checks early.
    private CancellationTokenSource? _wait;

    /// <summary>Raised when <see cref="Health"/> or <see cref="IsUnreachable"/> changes.</summary>
    public event Action? Changed;

    /// <summary>
    /// The last health answer: the one cached on the device until the API answers, then the fresh one.
    /// </summary>
    public HealthResponse? Health { get; private set; }

    public bool HealthIsFresh { get; private set; }

    // Virtual only so a test can replace it.
    public virtual bool IsUnreachable { get; private set; }

    /// <summary>
    /// Reads the answer cached on the device, so the first render can show it. Does nothing once an
    /// answer is known.
    /// </summary>
    public void ReadCache() => Health ??= ReadCachedHealth();

    /// <summary>
    /// Starts the first check, and a check each time the app comes back to the foreground. Called
    /// after the first render: setting up HTTP and the JS callback takes time on a phone, and the
    /// first screen does not need it. Later calls do nothing.
    /// </summary>
    /// <remarks>
    /// The task ends when a check gets the health answer. While the API is unreachable, it is the
    /// retry loop, so code after an await of this task waits until the API answers.
    /// </remarks>
    public async Task StartChecksAsync()
    {
        if (_reference is not null)
            return;

        _reference = DotNetObjectReference.Create(this);
        // Lets the other components finish their first OnAfterRender, such as the page the app
        // starts on, which records the start time, before this work runs.
        await Task.Yield();
        ((IJSInProcessRuntime)js).InvokeVoid("rsipe.visibility.subscribe", _reference);
        await CheckAsync();
    }

    /// <summary>
    /// Called by js/app.js when the app comes back to the foreground.
    /// </summary>
    [JSInvokable]
    public Task OnVisibleAsync() => CheckAsync();

    /// <summary>
    /// A call failed with a network error, a time-out or a 503: the app counts as offline. Starts the health
    /// checks when none runs, so a health 200 marks the app online again by itself.
    /// </summary>
    public void ReportFailedCall() => MarkUnreachableAndCheck();

    /// <summary>
    /// True when a reply of js/photo.js says that there was no answer (status 0) or a 503: the browser sends photos itself,
    /// so <see cref="ApiCall"/> does not see such a call and the caller reports it.
    /// </summary>
    public static bool MeansOffline(string photoReply) =>
        photoReply.StartsWith("0\t", StringComparison.Ordinal) || photoReply.StartsWith("503\t", StringComparison.Ordinal);

    /// <summary>
    /// Called by js/app.js when the browser goes offline: the app counts as offline at once, without waiting
    /// for a call to fail.
    /// </summary>
    [JSInvokable]
    public Task OnBrowserOfflineAsync()
    {
        MarkUnreachableAndCheck();
        return Task.CompletedTask;
    }

    /// <summary>
    /// Called by js/app.js when the browser is back online: asks the health now. Only a 200 marks the app
    /// online again, so a captive portal's answer does not.
    /// </summary>
    [JSInvokable]
    public async Task OnBrowserOnlineAsync()
    {
        if (_wait is { } wait)
        {
            await wait.CancelAsync();
        }

        await CheckAsync();
    }

    public void Dispose() => _reference?.Dispose();

    // Protected only so a test can raise the event of a replacement.
    protected void RaiseChanged() => Changed?.Invoke();

    // Marks the app offline and starts the health checks when none runs, so a health 200 ends it.
    private void MarkUnreachableAndCheck()
    {
        if (!IsUnreachable)
        {
            IsUnreachable = true;
            RaiseChanged();
        }

        if (!_checking)
        {
            _ = CheckAsync();
        }
    }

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
                    storage.Set(VersionStorageKey, fresh.Version);
                    RaiseChanged();
                    return;
                }

                if (!IsUnreachable)
                {
                    IsUnreachable = true;
                    RaiseChanged();
                }

                using var wait = _wait = new CancellationTokenSource();
                await Task.Delay(RetryInterval, wait.Token)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
                _wait = null;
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

    // CheckAsync stores the version only after a 200 with the health JSON, so a cached version stands
    // for an answer that was ok.
    private HealthResponse? ReadCachedHealth() =>
        storage.Get(VersionStorageKey) is { Length: > 0 } version ? new HealthResponse(HealthStatus.Ok, version) : null;
}

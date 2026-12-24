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
/// A failed API call (a network error, a time-out or a status of <see cref="IsDown"/>, reported by
/// <see cref="ApiCall"/>) only starts a check: one slow or refused call does not mark a healthy server unreachable.
/// The browser's own offline event marks it unreachable at once.
/// </summary>
/// <remarks>
/// When the app is down, Apache answers with an HTML page and 503, or Cloudflare with its own 502
/// page, so only a 200 with the health JSON counts as reachable.
/// </remarks>
public class ApiStatus(HttpClient http, BrowserStorage storage, IJSRuntime js, ILogger<ApiStatus> logger, TimeProvider? time = null) : IDisposable
{
    public static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(10);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(5);

    private readonly TimeProvider _time = time ?? TimeProvider.System;

    // Only the version: the first screen shows nothing else of the answer. As plain text it needs no
    // JSON before the first render; building the JSON metadata of a type takes tens of ms on a phone.
    private const string VersionStorageKey = "rsipe.apiVersion";

    private DotNetObjectReference<ApiStatus>? _reference;
    private bool _checking;
    // True when the next health answer raises Changed also when it changes nothing, so failed loads run again.
    private bool _announce;
    // Ends the wait between two checks early.
    private CancellationTokenSource? _wait;
    // Completes at the next answer of the check, for TryAgainAsync.
    private TaskCompletionSource? _answer;

    /// <summary>
    /// Raised when <see cref="Health"/> or <see cref="IsUnreachable"/> changes, and by the answer to a check of the start,
    /// the foreground or the browser's online event. The check after a failed call raises it only for a change:
    /// else a load that fails on a healthy server would run again at once, past its retry schedule.
    /// </summary>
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
        await CheckAsync(announce: true);
    }

    /// <summary>
    /// Called by js/app.js when the app comes back to the foreground.
    /// </summary>
    [JSInvokable]
    public Task OnVisibleAsync() => CheckAsync(announce: true);

    /// <summary>
    /// A call failed: a network error, a time-out or a status of <see cref="IsDown"/>. Starts a health check when none
    /// runs: the app counts as offline only when that check fails too.
    /// </summary>
    public void ReportFailedCall() => _ = CheckAsync(announce: false);

    /// <summary>
    /// The statuses of an app that did not answer: 502, 503 and 504 of Apache or Cloudflare, and Cloudflare's own
    /// 520 to 527 and 530.
    /// </summary>
    public static bool IsDown(int status) => status is (>= 502 and <= 504) or (>= 520 and <= 527) or 530;

    /// <summary>
    /// True when a reply of js/photo.js says that there was no answer (status 0) or a status of <see cref="IsDown"/>: the
    /// browser sends photos itself, so <see cref="ApiCall"/> does not see such a call and the caller reports it.
    /// </summary>
    public static bool MeansOffline(string photoReply) =>
        int.TryParse(photoReply.AsSpan(0, Math.Max(photoReply.IndexOf('\t'), 0)), out var status) && (status == 0 || IsDown(status));

    /// <summary>
    /// Called by js/app.js when the browser goes offline: the app counts as offline at once, without waiting
    /// for a call to fail.
    /// </summary>
    [JSInvokable]
    public Task OnBrowserOfflineAsync()
    {
        MarkUnreachable();
        // Starts the checks when none runs, so a health 200 ends it.
        _ = CheckAsync(announce: false);
        return Task.CompletedTask;
    }

    /// <summary>
    /// An offline page's "Try again": asks the health now, as <see cref="OnBrowserOnlineAsync"/> does, and ends at the next
    /// answer, also a failed one. <see cref="IsUnreachable"/> then says which it was.
    /// </summary>
    public async Task TryAgainAsync()
    {
        // Taken before the check is asked, so an answer that comes at once is not missed.
        var answer = (_answer ??= new(TaskCreationOptions.RunContinuationsAsynchronously)).Task;
        _ = OnBrowserOnlineAsync();
        await answer;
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

        await CheckAsync(announce: true);
    }

    public void Dispose() => _reference?.Dispose();

    // Protected only so a test can raise the event of a replacement.
    protected void RaiseChanged() => Changed?.Invoke();

    private void MarkUnreachable()
    {
        if (!IsUnreachable)
        {
            IsUnreachable = true;
            RaiseChanged();
        }
    }

    // One check at a time: while the API is unreachable, the retry loop is the check.
    private async Task CheckAsync(bool announce)
    {
        _announce |= announce;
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
                    var changed = IsUnreachable || !HealthIsFresh || fresh != Health;
                    Health = fresh;
                    HealthIsFresh = true;
                    IsUnreachable = false;
                    storage.Set(VersionStorageKey, fresh.Version);
                    if (changed || _announce)
                    {
                        _announce = false;
                        RaiseChanged();
                    }

                    return;
                }

                MarkUnreachable();
                Answered();
                using var wait = _wait = new CancellationTokenSource();
                await Task.Delay(RetryInterval, _time, wait.Token)
                    .ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing | ConfigureAwaitOptions.ContinueOnCapturedContext);
                _wait = null;
            }
        }
        finally
        {
            _checking = false;
            Answered();
        }
    }

    private void Answered()
    {
        _answer?.SetResult();
        _answer = null;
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

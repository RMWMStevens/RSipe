namespace RSipe.Client.Services;

/// <summary>
/// Asks the API who is signed in (<c>/api/v1/me</c>) and keeps asking, on the <see cref="RetryLoop"/> schedule, until the
/// answer settles it. One per app, scoped like the API classes it uses.
/// </summary>
/// <remarks>
/// A 200, a 401 and a 404 settle it. Any other answer, no answer in <see cref="ApiStatus.RequestTimeout"/> or an answer the
/// app can't read is a failure and is asked again, also in a tab that stays visible. While the API is unreachable the loop
/// pauses; <see cref="ApiStatus.Changed"/> (the API is back, or the app is back in the foreground) asks at once and starts
/// the schedule from the top. An answer that comes after who is signed in changed another way (a sign-in, a sign-out, a 401
/// on a page) is dropped. Docs: docs/features/accounts.md.
/// </remarks>
public sealed class AccountRefresh(AccountApi accounts, AccountStore account, ApiStatus api) : IDisposable
{
    private CancellationTokenSource? _run;
    private bool _subscribed;

    /// <summary>A test replaces the wait of <see cref="RetryLoop"/>.</summary>
    public Func<TimeSpan, CancellationToken, Task>? Delay { get; init; }

    /// <summary>True while the last answer was a failure that is asked again: the app does not know who is signed in.</summary>
    public bool Failed { get; private set; }

    /// <summary>
    /// Asks now, and again after each failure until it settles. The task ends when it settles, when the API is unreachable
    /// (the loop is paused), or when a newer run took over. It never throws.
    /// </summary>
    public async Task StartAsync()
    {
        if (!_subscribed)
        {
            _subscribed = true;
            api.Changed += OnApiChanged;
        }

        var older = _run;
        var run = _run = new CancellationTokenSource();
        try
        {
            if (older is not null)
            {
                await older.CancelAsync();
                older.Dispose();
            }

            // Behind the health check's start, as the first screen needs neither (docs/fast-start.md, rule 5).
            await Task.Yield();
            if (await TryAsync(run.Token) is { } first)
            {
                await RetryLoop.RunAsync(first, () => TryAsync(run.Token), () => api.IsUnreachable, run.Token, Delay);
            }
        }
        catch (Exception exception)
        {
            // Runs in the background, so nobody awaits it: an unexpected error is reported (without the error bar) instead of lost.
            ClientErrorLogger.ReportHandled($"Asking who is signed in failed unexpectedly: {exception.Message}", exception.ToString());
        }
    }

    public void Dispose()
    {
        api.Changed -= OnApiChanged;
        _run?.Cancel();
        _run?.Dispose();
        _run = null;
    }

    // The API answers after it could not be reached, or the app is back in the foreground: ask again from the top.
    private void OnApiChanged()
    {
        if (Failed && !api.IsUnreachable)
        {
            _ = StartAsync();
        }
    }

    // Returns null when it settled or the answer was dropped, else the least wait before the next ask.
    private async Task<TimeSpan?> TryAsync(CancellationToken cancellation)
    {
        var version = account.Version;
        var result = await accounts.MeAsync();
        if (cancellation.IsCancellationRequested)
            return null;

        Failed = false;
        // Who is signed in was settled another way while the call was on its way.
        if (account.Version != version)
            return null;

        switch (result.Outcome)
        {
            case ApiOutcome.Ok:
                account.SignedIn(result.Value!);
                return null;
            case ApiOutcome.SignedOut:
                await account.SignedOutAsync(keepUnsent: true);
                return null;
            case ApiOutcome.NotFound:
                await account.LoginOffAsync();
                return null;
            default:
                Failed = true;
                return result.RetryAfter ?? TimeSpan.Zero;
        }
    }
}

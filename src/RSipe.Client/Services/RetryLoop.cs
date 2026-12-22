namespace RSipe.Client.Services;

/// <summary>
/// The one schedule for asking again after a call failed that the app has no Try again button for: after 2, 5, 15 and 30
/// seconds, then every 60. Who is signed in (<see cref="AccountRefresh"/>), the recipe lists and searches of the start screen and
/// the Find page (<c>RecipeSearchPage</c>) and the photo import cards on Home (<c>ImportJobCards</c>) use it.
/// </summary>
/// <remarks>
/// The caller makes the first call itself. Only a failure starts the loop, so a start where every call works has no timer
/// and no extra call.
/// </remarks>
public static class RetryLoop
{
    private static readonly TimeSpan[] Steps = [TimeSpan.FromSeconds(2), TimeSpan.FromSeconds(5), TimeSpan.FromSeconds(15), TimeSpan.FromSeconds(30)];
    private static readonly TimeSpan Every = TimeSpan.FromSeconds(60);

    /// <summary>The wait after the <paramref name="failures"/>th failure in a row, counted from 1.</summary>
    public static TimeSpan Wait(int failures) => failures <= Steps.Length ? Steps[failures - 1] : Every;

    /// <summary>
    /// Waits, then asks again, until <paramref name="attempt"/> answers null (settled), <paramref name="paused"/> is true
    /// after a wait (the API can't be reached: the app asks again when it answers, which starts the loop from the top), or
    /// <paramref name="cancellation"/> is cancelled.
    /// </summary>
    /// <param name="firstMinimum">The least wait after the failure the caller saw: a 429's Retry-After, else zero.</param>
    /// <param name="attempt">Asks once. Returns null when settled, else the least wait before the next ask.</param>
    /// <param name="delay">Waits; <see langword="null"/> is <see cref="Task.Delay(TimeSpan, CancellationToken)"/>. A test replaces it.</param>
    public static async Task RunAsync(
        TimeSpan firstMinimum,
        Func<Task<TimeSpan?>> attempt,
        Func<bool> paused,
        CancellationToken cancellation,
        Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        delay ??= Task.Delay;
        var minimum = firstMinimum;
        for (var failures = 1; ; failures++)
        {
            try
            {
                await delay(Max(Wait(failures), minimum), cancellation);
            }
            catch (OperationCanceledException)
            {
                return;
            }

            if (cancellation.IsCancellationRequested || paused())
                return;

            if (await attempt() is not { } next)
                return;

            minimum = next;
        }
    }

    /// <summary>
    /// <see cref="RunAsync"/> for a load with a failure flag: asks again while <paramref name="failed"/> is true. Another path (a
    /// pick, a changed query, a good health check) may settle the load while the loop waits: the loop then ends without a call.
    /// </summary>
    /// <param name="failed">True while the last call failed.</param>
    /// <param name="load">Makes the call, and sets what <paramref name="failed"/> reads.</param>
    /// <param name="paused">True while the API can't be reached.</param>
    /// <param name="cancellation">Ends the loop.</param>
    /// <param name="delay">Waits; <see langword="null"/> is <see cref="Task.Delay(TimeSpan, CancellationToken)"/>. A test replaces it.</param>
    public static Task WhileFailedAsync(
        Func<bool> failed, Func<Task> load, Func<bool> paused, CancellationToken cancellation, Func<TimeSpan, CancellationToken, Task>? delay = null) =>
        RunAsync(TimeSpan.Zero, async () =>
        {
            if (!failed())
                return null;

            await load();
            return failed() ? TimeSpan.Zero : null;
        }, paused, cancellation, delay);

    private static TimeSpan Max(TimeSpan a, TimeSpan b) => a > b ? a : b;
}

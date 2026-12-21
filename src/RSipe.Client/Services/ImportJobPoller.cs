namespace RSipe.Client.Services;

/// <summary>
/// The loop that asks for the photo import jobs while one still reads, for the cards on Home. It waits <see cref="Interval"/>,
/// asks only when the page is visible, and ends when no job reads any more or when it is cancelled (the page closed). One call
/// of the API is a few hundred bytes.
/// </summary>
public static class ImportJobPoller
{
    /// <summary>The time between two calls.</summary>
    public static readonly TimeSpan Interval = TimeSpan.FromSeconds(3);

    /// <summary>
    /// Runs the loop. <paramref name="pollOnce"/> asks for the jobs and returns true while one still reads (also when the call failed,
    /// so a short outage does not stop the loop). <paramref name="delay"/> waits; <see langword="null"/> is
    /// <see cref="Task.Delay(TimeSpan, CancellationToken)"/>, and a test replaces it.
    /// </summary>
    public static async Task RunAsync(
        Func<Task<bool>> pollOnce, Func<bool> isVisible, CancellationToken cancellation, Func<TimeSpan, CancellationToken, Task>? delay = null)
    {
        delay ??= Task.Delay;
        try
        {
            while (!cancellation.IsCancellationRequested)
            {
                await delay(Interval, cancellation);
                if (isVisible() && !await pollOnce())
                    return;
            }
        }
        catch (OperationCanceledException) when (cancellation.IsCancellationRequested)
        {
            // The page closed.
        }
    }
}

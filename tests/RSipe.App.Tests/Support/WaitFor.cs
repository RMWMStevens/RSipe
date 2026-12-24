namespace RSipe.App.Tests.Support;

// Waits until the condition holds, polling in real time; the code under test runs on the test clock. The what names
// the wait, so a timeout says which one failed.
public static class WaitFor
{
    public static async Task Async(Func<bool> condition, string what)
    {
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        try
        {
            while (!condition())
            {
                await Task.Delay(10, timeout.Token);
            }
        }
        catch (OperationCanceledException) when (timeout.IsCancellationRequested)
        {
            throw new TimeoutException($"The wait for {what} did not finish within 15 seconds.");
        }
    }
}

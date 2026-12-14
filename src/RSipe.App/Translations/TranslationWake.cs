using System.Threading.Channels;

namespace RSipe.App.Translations;

/// <summary>
/// Wakes the translation sweep after a publish or a save, so a recipe is translated within a minute instead of at the next timed sweep. Many
/// wakes in a row count as one.
/// </summary>
public sealed class TranslationWake
{
    private readonly Channel<bool> _signal = Channel.CreateBounded<bool>(new BoundedChannelOptions(1) { FullMode = BoundedChannelFullMode.DropWrite });

    public void Wake() => _signal.Writer.TryWrite(true);

    /// <summary>Waits until a wake comes or <paramref name="timeout"/> passes; returns true for a wake.</summary>
    internal async Task<bool> WaitAsync(TimeSpan timeout, CancellationToken cancellationToken)
    {
        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(timeout);
        try
        {
            await _signal.Reader.ReadAsync(limit.Token);
            return true;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }
    }
}

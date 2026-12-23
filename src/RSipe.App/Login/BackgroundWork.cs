using System.Threading.Channels;

namespace RSipe.App.Login;

/// <summary>
/// The queue of the login's background work: work that should not hold up the answer, such as mailing a
/// sign-in code or the push about a join request (the photo sweep has its own service).
/// <see cref="BackgroundWorkService"/> runs one piece at a time, in order, each in its own DI scope.
/// </summary>
public sealed class BackgroundWork
{
    private readonly Channel<Func<IServiceProvider, CancellationToken, Task>> _queue =
        Channel.CreateUnbounded<Func<IServiceProvider, CancellationToken, Task>>(new UnboundedChannelOptions { SingleReader = true });

    /// <summary>Queues the work. It gets the services of its own scope and the app's stop token.</summary>
    public void Enqueue(Func<IServiceProvider, CancellationToken, Task> work)
    {
        if (!_queue.Writer.TryWrite(work))
            throw new InvalidOperationException("The background runner has stopped.");
    }

    internal ChannelReader<Func<IServiceProvider, CancellationToken, Task>> Reader => _queue.Reader;
}

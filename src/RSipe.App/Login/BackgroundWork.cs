using System.Threading.Channels;

namespace RSipe.App.Login;

/// <summary>
/// The app's one background runner: work that should not hold up the answer, such as mailing a
/// sign-in code. Runs one piece at a time, in order, each in its own DI scope.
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

/// <summary>Runs the work of <see cref="BackgroundWork"/>. A failure is logged and the next piece runs.</summary>
public sealed class BackgroundWorkService(BackgroundWork work, IServiceScopeFactory scopes, ILogger<BackgroundWorkService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await foreach (var piece in work.Reader.ReadAllAsync(stoppingToken))
        {
            try
            {
                await using var scope = scopes.CreateAsyncScope();
                await piece(scope.ServiceProvider, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                return;
            }
            catch (Exception exception)
            {
                logger.LogError(exception, "Background work failed");
            }
        }
    }
}

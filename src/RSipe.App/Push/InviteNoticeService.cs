namespace RSipe.App.Push;

/// <summary>
/// Sends the invitation notices that wait in the <see cref="InviteNoticeQueue"/>, one at a time, as they come in. A failed
/// notice is logged and not tried again; the next one still goes.
/// </summary>
public sealed class InviteNoticeService(InviteNoticeQueue queue, IServiceScopeFactory scopes, ILogger<InviteNoticeService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await foreach (var invite in queue.ReadAllAsync(stoppingToken))
            {
                await SendAsync(invite, stoppingToken);
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
        }
    }

    private async Task SendAsync(InviteMade invite, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<InviteNoticeOrchestrator>().SendAsync(invite, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The invitation notice for group {GroupId} failed", invite.GroupId);
        }
    }
}

using Microsoft.Extensions.Options;
using RSipe.Lib.Translation;

namespace RSipe.App.Translations;

/// <summary>
/// Runs the translation sweep: the first time a minute after the start, then every <see cref="TranslationOptions.SweepMinutes"/> minutes, and
/// after a wake (<see cref="TranslationWake"/>) once <see cref="TranslationOptions.WakeDelaySeconds"/> have passed. A failed sweep is logged and the
/// next one still runs. Without a provider key the service logs that translation and AI import are off and ends.
/// </summary>
public sealed class TranslationSweepService(
    IServiceScopeFactory scopes, TranslationWake wake, IOptions<TranslationOptions> options, ILogger<TranslationSweepService> logger) : BackgroundService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMinutes(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        await using (var scope = scopes.CreateAsyncScope())
        {
            if (scope.ServiceProvider.GetService<ITranslator>() is null)
            {
                logger.LogWarning("Recipe translation and AI import are off: set Mistral__ApiKey (for example in /etc/rsipe-com/app.env) to turn them on");
                return;
            }
        }

        try
        {
            await Task.Delay(FirstDelay, stoppingToken);
            while (true)
            {
                await SweepOnceAsync(stoppingToken);
                if (await wake.WaitAsync(TimeSpan.FromMinutes(options.Value.SweepMinutes), stoppingToken))
                {
                    await Task.Delay(TimeSpan.FromSeconds(options.Value.WakeDelaySeconds), stoppingToken);
                }
            }
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
        }
    }

    /// <summary>Sweeps once. A failure is logged, not thrown.</summary>
    public async Task SweepOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopes.CreateAsyncScope();
            await scope.ServiceProvider.GetRequiredService<TranslationOrchestrator>().SweepAsync(cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Translation sweep failed");
        }
    }
}

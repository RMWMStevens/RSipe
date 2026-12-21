using RSipe.App.Push;
using RSipe.Lib.Import;

namespace RSipe.App.Import;

/// <summary>
/// Reads the photo imports that wait in the <see cref="ImportJobQueue"/>: up to <see cref="Workers"/> at the same time, so
/// one slow read does not hold up the others. A read ends its job as done or failed, and then sends the member a push
/// (<see cref="ImportNoticeOrchestrator"/>). A read that fails is logged and ends its job as failed; the next one still goes.
/// A read that is still waiting or running when the app stops is lost: the job is then reported as stopped.
/// </summary>
public sealed class ImportJobService(ImportJobQueue queue, IServiceScopeFactory scopes, ILogger<ImportJobService> logger) : BackgroundService
{
    /// <summary>The most reads at the same time. Mistral's limits are not measured above this.</summary>
    public const int Workers = 3;

    private const string LogCategory = "RSipe.App.Import";

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.WhenAll(Enumerable.Range(0, Workers).Select(_ => WorkAsync(stoppingToken)));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
        }
    }

    private async Task WorkAsync(CancellationToken stoppingToken)
    {
        await foreach (var work in queue.ReadAllAsync(stoppingToken))
        {
            try
            {
                await ReadAsync(work, stoppingToken);
            }
            catch (Exception exception) when (exception is not OperationCanceledException)
            {
                logger.LogError(exception, "Import job {JobId} failed", work.JobId);
            }
            finally
            {
                queue.Release(work.JobId);
            }
        }
    }

    private async Task ReadAsync(ImportJobWork work, CancellationToken cancellationToken)
    {
        await using var scope = scopes.CreateAsyncScope();
        var jobs = scope.ServiceProvider.GetRequiredService<ImportJobOrchestrator>();
        var log = scope.ServiceProvider.GetRequiredService<ILoggerFactory>().CreateLogger(LogCategory);
        string? name = null;
        AiImportReason? failure = null;
        try
        {
            // The endpoint refuses a photo when there is no reader, so a queued job always has one; a missing registration ends the job failed here.
            var reader = scope.ServiceProvider.GetRequiredService<IRecipeReader>();
            var result = await reader.ReadPhotosAsync(work.Photos, cancellationToken);
            // The member's pick overrides the language the AI read; null (Auto) keeps the AI's own.
            var recipe = work.Language is { } language ? result.Recipe with { Language = language } : result.Recipe;
            if (recipe.Ingredients.Count == 0 && recipe.Steps.Count == 0)
            {
                log.LogInformation("Import job {JobId}: no recipe found, {InputTokens} tokens in, {OutputTokens} out", work.JobId, result.InputTokens, result.OutputTokens);
                failure = AiImportReason.NoRecipe;
            }
            else
            {
                log.LogInformation("Import job {JobId}: read, {InputTokens} tokens in, {OutputTokens} out", work.JobId, result.InputTokens, result.OutputTokens);
                await jobs.DoneAsync(work.JobId, recipe, cancellationToken);
                name = recipe.Name;
            }
        }
        catch (RecipeReadException exception)
        {
            failure = AiImportEndpoints.ReasonOf(log, "job " + work.JobId, exception);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            log.LogError(exception, "Import job {JobId}: the read failed", work.JobId);
            failure = AiImportReason.Failed;
        }

        if (failure is { } reason)
        {
            await jobs.FailedAsync(work.JobId, reason, cancellationToken);
        }

        await jobs.TellAsync(work.UserId, work.JobId, failure is null, name, cancellationToken);
    }
}

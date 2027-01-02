using RSipe.App.Push;
using RSipe.App.Recipes;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.App.Import;

/// <summary>
/// Reads the imports that wait in the <see cref="ImportJobQueue"/>: up to <see cref="Workers"/> at the same time, so
/// one slow read does not hold up the others. A read ends its job as done or failed, and then sends the member a push
/// (<see cref="ImportNoticeOrchestrator"/>). A read that fails is logged and ends its job through
/// <see cref="ImportJobOrchestrator.EndFailedReadAsync"/>: a photo job as failed, a text job as done with the parser's recipe
/// from its start; the next one still goes. A read that is still waiting or running when the app stops is lost: the job is then
/// reported as stopped.
/// </summary>
public sealed class ImportJobService(ImportJobQueue queue, IServiceScopeFactory scopes, ILogger<ImportJobService> logger) : BackgroundService
{
    /// <summary>The most reads at the same time. Mistral's limits are not measured above this.</summary>
    public const int Workers = 3;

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
        string? name = null;
        AiImportReason? failure = null;
        var done = false;
        try
        {
            // The endpoint refuses an import when there is no reader, so a queued job always has one; a missing registration ends the job as a failed read here.
            var reader = scope.ServiceProvider.GetRequiredService<IRecipeReader>();
            var recipes = scope.ServiceProvider.GetRequiredService<RecipeOrchestrator>();
            var checkedIngredients = await recipes.ListCheckedIngredientsAsync(cancellationToken);
            var result = work.Text is { } text
                ? await reader.ReadTextAsync(text, checkedIngredients, cancellationToken)
                : await reader.ReadPhotosAsync(work.Photos, checkedIngredients, cancellationToken);
            // The member's pick overrides the language the AI read; null (Auto) keeps the AI's own.
            var recipe = work.Language is { } language ? result.Recipe with { Language = language } : result.Recipe;
            if (recipe.Ingredients.Any(line => line.SuggestedText is not null))
            {
                recipe = ValidateSuggestions(recipe, checkedIngredients, await recipes.ListGramsPerCupAsync(cancellationToken));
            }
            if (recipe.Ingredients.Count == 0 && recipe.Steps.Count == 0)
            {
                logger.LogInformation("Import job {JobId}: no recipe found, {InputTokens} tokens in, {OutputTokens} out", work.JobId, result.InputTokens, result.OutputTokens);
                failure = AiImportReason.NoRecipe;
            }
            else
            {
                logger.LogInformation("Import job {JobId}: read, {InputTokens} tokens in, {OutputTokens} out", work.JobId, result.InputTokens, result.OutputTokens);
                await jobs.DoneAsync(work.JobId, recipe, cancellationToken);
                name = recipe.Name;
                done = true;
            }
        }
        catch (RecipeReadException exception)
        {
            failure = AiImportEndpoints.ReasonOf(logger, "job " + work.JobId, exception);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Import job {JobId}: the read failed", work.JobId);
            failure = AiImportReason.Failed;
        }

        if (failure is { } reason)
        {
            // One ending for both kinds: a text job ends done with the parser's recipe from its start, a photo job as failed.
            var (_, endedDone, endedName) = await jobs.EndFailedReadAsync(work.JobId, reason, cancellationToken);
            done = endedDone;
            name = endedName;
        }

        await jobs.TellAsync(work.UserId, work.JobId, done, name, cancellationToken);
    }

    // The browser checks again against its catalogue. Here, only a suggestion for a checked name reaches the stored job.
    private static ImportedRecipe ValidateSuggestions(
        ImportedRecipe recipe, IReadOnlyList<IngredientName> checkedIngredients, IReadOnlyList<GramsPerCup> grams)
    {
        var parser = new IngredientLineParser(
            checkedIngredients, grams.ToDictionary(gram => gram.IngredientId, gram => gram.Grams), recipe.Language);
        return recipe with
        {
            Ingredients = recipe.Ingredients.Select(line =>
                line.SuggestedText is null || parser.ParseCatalogueSuggestion(line.SuggestedText) is not null
                    ? line
                    : line with { SuggestedText = null }).ToList(),
        };
    }
}

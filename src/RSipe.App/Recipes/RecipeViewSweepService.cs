using Microsoft.EntityFrameworkCore;
using RSipe.DAL;

namespace RSipe.App.Recipes;

/// <summary>
/// Once a day, the first time a few minutes after the start (so the start does no database work), folds the view
/// rows that left the 12-month window (<see cref="ViewRetention"/>) into their recipe's <c>OlderViews</c> and deletes
/// them. The total holds no member and no day. A failed run is logged without personal data; the next day's run
/// still runs. See docs/features/pins-and-views.md.
/// </summary>
public sealed class RecipeViewSweepService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<RecipeViewSweepService> logger) : BackgroundService
{
    private static readonly TimeSpan FirstDelay = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try
        {
            await Task.Delay(FirstDelay, stoppingToken);
            using var timer = new PeriodicTimer(Interval);
            do
            {
                await SweepOnceAsync(stoppingToken);
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
        catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
        {
            // The app is stopping.
        }
    }

    /// <summary>Folds and deletes the old rows once, in one transaction with one cutoff. A failure is logged, not thrown.</summary>
    public async Task SweepOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            var cutoff = ViewRetention.Cutoff(clock);
            await using var scope = scopes.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<RSipeDbContext>();
            await using var transaction = await database.Database.BeginTransactionAsync(cancellationToken);

            // A new view always has today's day, so no row older than the cutoff can be added between the update and the delete.
            var recipes = await database.Recipes
                .Where(recipe => database.RecipeViews.Any(view => view.RecipeId == recipe.Id && view.Day < cutoff))
                .ExecuteUpdateAsync(set => set.SetProperty(
                    recipe => recipe.OlderViews,
                    recipe => recipe.OlderViews + database.RecipeViews.Count(view => view.RecipeId == recipe.Id && view.Day < cutoff)), cancellationToken);
            var rows = await database.RecipeViews.Where(view => view.Day < cutoff).ExecuteDeleteAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);

            if (rows > 0)
            {
                logger.LogInformation("View sweep folded {Views} old views of {Recipes} recipes into their totals", rows, recipes);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "View sweep failed");
        }
    }
}

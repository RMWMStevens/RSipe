using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.DAL;

namespace RSipe.App.Recipes;

/// <summary>
/// Once a day, the first time a few minutes after the start (so the start does no database work), deletes the cooked
/// rows whose day is more than 12 months back (<see cref="ViewRetention.Months"/>). Unlike the view sweep it leaves no
/// total: what someone ate is deleted outright. Until the sweep has run, the reads count only rows inside the window,
/// so an older row counts for nothing either way. A failed run is logged without personal data; the next day's run
/// still runs. See docs/features/cooked-meals.md.
/// </summary>
public sealed class CookedSweepService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<CookedSweepService> logger) : DailySweepService
{
    /// <summary>Deletes the old rows once. A failure is logged, not thrown.</summary>
    public override async Task SweepOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            var cutoff = ViewRetention.Cutoff(clock);
            await using var scope = scopes.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<RSipeDbContext>();
            var rows = await database.CookedMeals.Where(row => row.Day < cutoff).ExecuteDeleteAsync(cancellationToken);
            if (rows > 0)
            {
                logger.LogInformation("Cooked meal sweep deleted {Rows} old rows", rows);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Cooked meal sweep failed");
        }
    }
}

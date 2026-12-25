using Microsoft.EntityFrameworkCore;
using RSipe.App.Hosting;
using RSipe.DAL;

namespace RSipe.App.Week;

/// <summary>
/// Once a day, the first time a few minutes after the start (so the start does no database work), deletes the meals whose
/// last day is more than 12 months back (<see cref="Months"/>), and the ready-to-eat items and notes whose day is. A failed
/// run is logged without personal data; the next day's run still runs. See docs/features/week-plan.md.
/// </summary>
public sealed class WeekMealSweepService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<WeekMealSweepService> logger) : DailySweepService
{
    public const int Months = 12;

    /// <summary>Deletes the old meals once. A failure is logged, not thrown.</summary>
    public override async Task SweepOnceAsync(CancellationToken cancellationToken)
    {
        try
        {
            var cutoff = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime).AddMonths(-Months);
            await using var scope = scopes.CreateAsyncScope();
            var database = scope.ServiceProvider.GetRequiredService<RSipeDbContext>();
            // The first condition is implied by the second on purpose: it lets the query use the Day index.
            var rows = await database.PlannedMeals
                .Where(meal => meal.Day < cutoff && meal.Day.AddDays(meal.Days - 1) < cutoff)
                .ExecuteDeleteAsync(cancellationToken);
            if (rows > 0)
            {
                logger.LogInformation("Week meal sweep deleted {Meals} old meals", rows);
            }

            var entries = await database.DayEntries.Where(entry => entry.Day < cutoff).ExecuteDeleteAsync(cancellationToken);
            if (entries > 0)
            {
                logger.LogInformation("Week meal sweep deleted {Entries} old day entries", entries);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Week meal sweep failed");
        }
    }
}

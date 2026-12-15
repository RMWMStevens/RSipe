using Microsoft.EntityFrameworkCore;
using RSipe.DAL;

namespace RSipe.App.Week;

/// <summary>
/// Once a day, the first time a few minutes after the start (so the start does no database work), deletes the meals whose
/// last day is more than 12 months back (<see cref="Months"/>). A failed run is logged without personal data; the next
/// day's run still runs. See docs/features/week-plan.md.
/// </summary>
public sealed class WeekMealSweepService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<WeekMealSweepService> logger) : BackgroundService
{
    public const int Months = 12;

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

    /// <summary>Deletes the old meals once. A failure is logged, not thrown.</summary>
    public async Task SweepOnceAsync(CancellationToken cancellationToken)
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
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "Week meal sweep failed");
        }
    }
}

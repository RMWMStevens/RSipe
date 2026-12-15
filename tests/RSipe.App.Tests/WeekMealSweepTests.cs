using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Tests.Support;
using RSipe.App.Week;
using RSipe.DAL.Entities;

namespace RSipe.App.Tests;

/// <summary>
/// The 12-month window of the week plan: the daily sweep deletes a meal whose last day is before the same day 12 months
/// back. The test clock stands at 8 Dec 2026, so the first day inside the window is 8 Dec 2025.
/// See docs/features/week-plan.md.
/// </summary>
public sealed class WeekMealSweepTests : IAsyncLifetime
{
    private static readonly DateOnly Cutoff = new(2025, 12, 8);

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private int _owner;
    private int _recipe;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _owner = await _app.AddMemberAsync("Mia", "mia@example.com");
        var client = _app.ClientWithSession(await _app.SignInAsync("mia@example.com"));
        _recipe = (await WeekKit.PublishedRecipeAsync(client)).Id;
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task AddMealsAsync(params (DateOnly Day, int Days)[] meals) =>
        _app.WithDatabaseAsync(async database =>
        {
            foreach (var (day, days) in meals)
            {
                database.PlannedMeals.Add(new PlannedMeal { OwnerId = _owner, RecipeId = _recipe, Day = day, Days = days, People = 2, Servings = 2, CreatedAt = DateTime.UtcNow });
            }

            await database.SaveChangesAsync(Token);
            return 0;
        });

    private Task<List<DateOnly>> DaysLeftAsync() =>
        _app.WithDatabaseAsync(database => database.PlannedMeals.OrderBy(meal => meal.Day).Select(meal => meal.Day).ToListAsync(Token));

    [Fact]
    public async Task Sweep_DeletesAMealWhoseLastDayIsBeforeTheCutoff_AndKeepsTheOthers()
    {
        // Last days: 7 Dec 2025 (out), 8 Dec 2025 (the cutoff: in), and a meal of today.
        await AddMealsAsync((Cutoff.AddDays(-4), 4), (Cutoff.AddDays(-3), 4), (new DateOnly(2026, 12, 8), 1));

        await _app.Services.GetRequiredService<WeekMealSweepService>().SweepOnceAsync(Token);

        Assert.Equal([Cutoff.AddDays(-3), new DateOnly(2026, 12, 8)], await DaysLeftAsync());
    }

    [Fact]
    public async Task Sweep_ALongMealStartedBeforeTheCutoffButStillRunning_IsKept()
    {
        await AddMealsAsync((Cutoff.AddDays(-2), 7));

        await _app.Services.GetRequiredService<WeekMealSweepService>().SweepOnceAsync(Token);

        Assert.Single(await DaysLeftAsync());
    }

    [Fact]
    public async Task Sweep_TheDatabaseFails_LogsAnError_AndDoesNotThrow()
    {
        // No migration ran for this factory, so the sweep's query fails: there is no PlannedMeals table.
        await using var unmigrated = new AppFactory();

        await unmigrated.Services.GetRequiredService<WeekMealSweepService>().SweepOnceAsync(Token);

        Assert.Single(unmigrated.Logs.Lines, line => line.Contains("Week meal sweep failed", StringComparison.Ordinal));
    }
}

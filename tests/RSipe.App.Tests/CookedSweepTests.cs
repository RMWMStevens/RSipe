using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Recipes;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;

namespace RSipe.App.Tests;

/// <summary>
/// The 12-month window of the cooked rows: the daily sweep deletes a row whose day is before the same day 12 months
/// back, and leaves no total, unlike the view sweep. The test clock stands at 8 Dec 2026, so the first day inside the
/// window is 8 Dec 2025. See docs/features/cooked-meals.md.
/// </summary>
public sealed class CookedSweepTests : IAsyncLifetime
{
    private static readonly DateOnly Cutoff = new(2025, 12, 8);

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private int _member;
    private int _recipe;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _member = await _app.AddMemberAsync("Mia", "mia@example.com");
        var client = _app.ClientWithSession(await _app.SignInAsync("mia@example.com"));
        _recipe = (await WeekKit.PublishedRecipeAsync(client)).Id;
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task AddRowsAsync(params DateOnly[] days) =>
        _app.WithDatabaseAsync(async database =>
        {
            foreach (var day in days)
            {
                database.CookedMeals.Add(new CookedMeal { RecipeId = _recipe, UserId = _member, Day = day });
            }

            await database.SaveChangesAsync(Token);
            return 0;
        });

    private Task<List<DateOnly>> DaysLeftAsync() =>
        _app.WithDatabaseAsync(database => database.CookedMeals.OrderBy(row => row.Day).Select(row => row.Day).ToListAsync(Token));

    [Fact]
    public async Task Sweep_DeletesARowBeforeTheCutoff_KeepsTheCutoffDay_AndLeavesNoTotal()
    {
        await AddRowsAsync(Cutoff.AddDays(-1), Cutoff, new DateOnly(2026, 12, 8));

        await _app.Services.GetRequiredService<CookedSweepService>().SweepOnceAsync(Token);

        Assert.Equal([Cutoff, new DateOnly(2026, 12, 8)], await DaysLeftAsync());
        // No total is left, unlike the view sweep that folds old views into the recipe's OlderViews.
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.Recipes.Where(recipe => recipe.Id == _recipe).Select(recipe => recipe.OlderViews).SingleAsync(Token)));
    }

    [Fact]
    public async Task Sweep_TheDatabaseFails_LogsAnError_AndDoesNotThrow()
    {
        // No migration ran for this factory, so the sweep's query fails: there is no CookedMeals table.
        await using var unmigrated = new AppFactory();

        await unmigrated.Services.GetRequiredService<CookedSweepService>().SweepOnceAsync(Token);

        Assert.Single(unmigrated.Logs.Lines, line => line.Contains("Cooked meal sweep failed", StringComparison.Ordinal));
    }
}

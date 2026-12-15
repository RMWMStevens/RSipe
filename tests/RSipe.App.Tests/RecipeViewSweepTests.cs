using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Recipes;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// The 12-month window of the views. The daily sweep sums the rows of older days into their recipe's total and drops
/// the rows, and "Popular" counts only the window, also between two runs. The test clock stands at 8 Dec 2026, so the
/// first day inside the window is 8 Dec 2025. See docs/features/pins-and-views.md.
/// </summary>
public sealed class RecipeViewSweepTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";

    private static readonly DateTime Created = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
    private static readonly DateOnly Cutoff = new(2025, 12, 8);

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private int _miaId;
    private int _basId;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _basId = await _app.AddMemberAsync("Bas", Bas);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<int> AddRecipeAsync(string name) =>
        _app.WithDatabaseAsync(async database =>
        {
            var recipe = new Recipe
            {
                AuthorId = _basId,
                Name = name,
                NameNormalized = name.ToLowerInvariant(),
                Types = RecipeTypes.Dinner,
                YieldAmount = 4,
                CreatedAt = Created,
                UpdatedAt = Created,
                PublishedAt = Created,
                Version = 3,
                ContentStamp = 2,
            };
            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return recipe.Id;
        });

    private Task AddViewsAsync(int recipe, params (int User, DateOnly Day)[] views) =>
        _app.WithDatabaseAsync(async database =>
        {
            foreach (var (user, day) in views)
            {
                database.RecipeViews.Add(new RecipeView { RecipeId = recipe, UserId = user, Day = day, LastOpenedAt = day.ToDateTime(new TimeOnly(10, 0), DateTimeKind.Utc) });
            }

            await database.SaveChangesAsync(Token);
            return 0;
        });

    private RecipeViewSweepService Sweep() => _app.Services.GetRequiredService<RecipeViewSweepService>();

    [Fact]
    public async Task Sweep_SumsRowsOlderThanTheWindowIntoTheRecipesTotal_AndKeepsTheRest()
    {
        var soup = await AddRecipeAsync("Soup");
        var stew = await AddRecipeAsync("Stew");
        await AddViewsAsync(soup, (_miaId, Cutoff.AddDays(-1)), (_basId, Cutoff.AddDays(-40)), (_miaId, Cutoff), (_basId, new DateOnly(2026, 12, 8)));
        await AddViewsAsync(stew, (_miaId, new DateOnly(2026, 6, 1)));

        await Sweep().SweepOnceAsync(Token);

        await _app.WithDatabaseAsync(async database =>
        {
            Assert.Equal(2, (await database.Recipes.SingleAsync(recipe => recipe.Id == soup, Token)).OlderViews);
            Assert.Equal(0, (await database.Recipes.SingleAsync(recipe => recipe.Id == stew, Token)).OlderViews);
            Assert.Equal([Cutoff, new DateOnly(2026, 12, 8)], await database.RecipeViews.Where(view => view.RecipeId == soup).OrderBy(view => view.Day).Select(view => view.Day).ToListAsync(Token));
            Assert.Equal(1, await database.RecipeViews.CountAsync(view => view.RecipeId == stew, Token));
            return 0;
        });
    }

    [Fact]
    public async Task Sweep_DoesNotChangeTheRecipesVersionOrContentStamp()
    {
        var soup = await AddRecipeAsync("Soup");
        await AddViewsAsync(soup, (_miaId, Cutoff.AddDays(-1)));

        await Sweep().SweepOnceAsync(Token);

        await _app.WithDatabaseAsync(async database =>
        {
            var recipe = await database.Recipes.AsNoTracking().SingleAsync(row => row.Id == soup, Token);
            Assert.Equal((1, 3, 2), (recipe.OlderViews, recipe.Version, recipe.ContentStamp));
            return 0;
        });
    }

    [Fact]
    public async Task Sweep_ASecondRunOnTheSameDay_ChangesNothing_AndALaterRunAddsToTheTotal()
    {
        var soup = await AddRecipeAsync("Soup");
        await AddViewsAsync(soup, (_miaId, Cutoff.AddDays(-1)), (_basId, Cutoff.AddDays(-2)));

        await Sweep().SweepOnceAsync(Token);
        await Sweep().SweepOnceAsync(Token);
        Assert.Equal(2, await _app.WithDatabaseAsync(database => database.Recipes.Select(recipe => recipe.OlderViews).SingleAsync(Token)));

        // Three days later the row of the cutoff day (8 Dec 2025) is out of the window too.
        await AddViewsAsync(soup, (_miaId, Cutoff));
        _app.Clock.Advance(TimeSpan.FromDays(3));
        await Sweep().SweepOnceAsync(Token);

        Assert.Equal(3, await _app.WithDatabaseAsync(database => database.Recipes.Select(recipe => recipe.OlderViews).SingleAsync(Token)));
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.RecipeViews.CountAsync(Token)));
    }

    [Fact]
    public async Task Sweep_TheDatabaseFails_LogsAnError_AndDoesNotThrow()
    {
        // No migration ran for this factory, so the sweep's query fails: there is no RecipeViews table.
        await using var unmigrated = new AppFactory();

        await unmigrated.Services.GetRequiredService<RecipeViewSweepService>().SweepOnceAsync(Token);

        var line = Assert.Single(unmigrated.Logs.Lines, line => line.Contains("View sweep failed", StringComparison.Ordinal));
        Assert.StartsWith("Error ", line, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Sweep_TheAppIsStopping_PassesTheCancellationOn()
    {
        using var cancelled = new CancellationTokenSource();
        await cancelled.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => Sweep().SweepOnceAsync(cancelled.Token));
        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains("View sweep failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Popular_CountsOnlyTheWindow_BeforeAndAfterTheSweep_AndRecentIsUnchanged()
    {
        var soup = await AddRecipeAsync("Soup");
        await AddViewsAsync(soup, (_miaId, Cutoff.AddDays(-1)), (_basId, Cutoff.AddDays(-9)), (_miaId, Cutoff), (_basId, Cutoff.AddDays(30)));
        var client = _app.ClientWithSession(await _app.SignInAsync(Mia));

        var before = await ListedAsync(client, soup);
        await Sweep().SweepOnceAsync(Token);
        var after = await ListedAsync(client, soup);

        Assert.Equal(2, before.Views);
        Assert.Equal(2, after.Views);
        Assert.Equal(before.LastOpenedAt, after.LastOpenedAt);
    }

    [Fact]
    public async Task Leave_RemovesTheMembersRows_AndKeepsTheTotal()
    {
        var soup = await AddRecipeAsync("Soup");
        await AddViewsAsync(soup, (_miaId, Cutoff.AddDays(-1)), (_miaId, new DateOnly(2026, 12, 8)), (_basId, new DateOnly(2026, 12, 8)));
        await Sweep().SweepOnceAsync(Token);
        var client = _app.ClientWithSession(await _app.SignInAsync(Mia));

        Assert.Equal(HttpStatusCode.NoContent, (await client.DeleteAsync(AccountPaths.Me, Token)).StatusCode);

        await _app.WithDatabaseAsync(async database =>
        {
            Assert.Empty(await database.RecipeViews.Where(view => view.UserId == _miaId).ToListAsync(Token));
            Assert.Equal(1, await database.RecipeViews.CountAsync(view => view.UserId == _basId, Token));
            Assert.Equal(1, (await database.Recipes.SingleAsync(recipe => recipe.Id == soup, Token)).OlderViews);
            return 0;
        });
    }

    [Fact]
    public async Task DeletingARecipe_RemovesItsRowsAndItsTotal()
    {
        var soup = await AddRecipeAsync("Soup");
        await AddViewsAsync(soup, (_miaId, Cutoff.AddDays(-1)), (_miaId, new DateOnly(2026, 12, 8)));
        await Sweep().SweepOnceAsync(Token);
        var author = _app.ClientWithSession(await _app.SignInAsync(Bas));

        Assert.Equal(HttpStatusCode.NoContent, (await author.DeleteAsync(RecipePaths.Recipe(soup), Token)).StatusCode);

        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.RecipeViews.CountAsync(Token)));
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.Recipes.CountAsync(Token)));
    }

    private static async Task<RecipeSummary> ListedAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipes, RSipeJsonContext.Default.RecipeSummaryArray, Token))!.Single(recipe => recipe.Id == id);
}

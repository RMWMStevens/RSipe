using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using RSipe.App.Recipes;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>
/// What a save that fails does to a view or a pin: a constraint error (two calls at the same moment) is not an error,
/// any other failure reaches the caller.
/// </summary>
public sealed class RecipeActivityOrchestratorTests : IAsyncLifetime
{
    private readonly AppFactory _app = new() { LoginEnabled = true };
    private int _member;
    private int _recipe;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _member = await _app.AddMemberAsync("Mia", "mia@example.com");
        _recipe = await _app.WithDatabaseAsync(async database =>
        {
            var created = new DateTime(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);
            var recipe = new Recipe
            {
                AuthorId = _member,
                Name = "Soup",
                NameNormalized = "soup",
                Types = RecipeTypes.Dinner,
                YieldAmount = 4,
                CreatedAt = created,
                UpdatedAt = created,
                PublishedAt = created,
                Version = 1,
            };
            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return recipe.Id;
        });
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task Pin_AnotherCallStoredTheSamePinFirst_IsNotAnError_AndKeepsOneRow()
    {
        var other = new BeforeSave(() =>
        {
            using var second = NewContext();
            second.RecipePins.Add(new RecipePin { RecipeId = _recipe, UserId = _member, PinnedAt = DateTime.UtcNow });
            second.SaveChanges();
        });
        await using var database = NewContext(other);

        var outcome = await new RecipeActivityOrchestrator(database, TimeProvider.System).PinAsync(_recipe, _member, Token);

        Assert.Equal(RecipeOutcome.Ok, outcome);
        Assert.Equal(1, await _app.WithDatabaseAsync(async verify => await verify.RecipePins.CountAsync(Token)));
    }

    [Fact]
    public async Task View_AnotherCallStoredTheSameDayFirst_IsNotAnError_AndKeepsOneRow()
    {
        var clock = new TestClock();
        var now = clock.GetUtcNow().UtcDateTime;
        var other = new BeforeSave(() =>
        {
            using var second = NewContext();
            second.RecipeViews.Add(new RecipeView { RecipeId = _recipe, UserId = _member, Day = DateOnly.FromDateTime(now), LastOpenedAt = now });
            second.SaveChanges();
        });
        await using var database = NewContext(other);

        var outcome = await new RecipeActivityOrchestrator(database, clock).CountViewAsync(_recipe, _member, Token);

        Assert.Equal(RecipeOutcome.Ok, outcome);
        Assert.Equal(1, await _app.WithDatabaseAsync(async verify => await verify.RecipeViews.CountAsync(Token)));
    }

    [Fact]
    public async Task Pin_TheSaveFailsForAnotherReason_ReachesTheCaller()
    {
        var failing = new BeforeSave(() => throw new DbUpdateException("The disk is full.", new IOException("disk full")));
        await using var database = NewContext(failing);

        await Assert.ThrowsAsync<DbUpdateException>(
            async () => await new RecipeActivityOrchestrator(database, TimeProvider.System).PinAsync(_recipe, _member, Token));
        Assert.Equal(0, await _app.WithDatabaseAsync(async verify => await verify.RecipePins.CountAsync(Token)));
    }

    private RSipeDbContext NewContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<RSipeDbContext>().UseSqlite(_app.ConnectionString).AddInterceptors(interceptors).Options);

    // Runs an action right before the context saves.
    private sealed class BeforeSave(Action action) : SaveChangesInterceptor
    {
        public override ValueTask<InterceptionResult<int>> SavingChangesAsync(
            DbContextEventData eventData, InterceptionResult<int> result, CancellationToken cancellationToken = default)
        {
            action();
            return ValueTask.FromResult(result);
        }
    }
}

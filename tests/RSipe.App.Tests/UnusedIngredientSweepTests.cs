using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Ingredients;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Food;

namespace RSipe.App.Tests;

/// <summary>The daily delete of the ingredients under "Not checked" that nothing uses. See docs/features/admin-ingredients.md.</summary>
public sealed class UnusedIngredientSweepTests : IAsyncLifetime
{
    private static readonly DateTime Now = new(2026, 12, 2, 12, 0, 0, DateTimeKind.Utc);

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private int _member;
    private int _unused;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _member = await _app.AddMemberAsync("Bo", "bo@example.com");
        _unused = await _app.AddIngredientAsync("zout en peper", null);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task SweepAsync() => _app.Services.GetRequiredService<UnusedIngredientSweepService>().SweepOnceAsync(Token);

    private Task<int> CheckedAsync() => _app.AddIngredientAsync(null, "sweep test rice", verified: true);

    private Task<bool> ExistsAsync(int id) =>
        _app.WithDatabaseAsync(database => database.Ingredients.AnyAsync(ingredient => ingredient.Id == id, Token));

    private Task AddAsync(Func<RSipeDbContext, object> row) =>
        _app.WithDatabaseAsync(async database =>
        {
            database.Add(row(database));
            await database.SaveChangesAsync(Token);
            return 0;
        });

    private async Task StaysAsync()
    {
        await SweepAsync();

        Assert.True(await ExistsAsync(_unused));
        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains("Ingredient sweep failed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Sweep_DeletesTheUnusedUnchecked_KeepsTheChecked_AndLogsTheCountWithoutNames()
    {
        var other = await _app.AddIngredientAsync(null, "wortels");
        var checkedOne = await _app.AddIngredientAsync(null, "lovage", verified: true);
        var count = await _app.WithDatabaseAsync(database => database.Ingredients.CountAsync(Token));

        await SweepAsync();

        Assert.False(await ExistsAsync(_unused));
        Assert.False(await ExistsAsync(other));
        Assert.True(await ExistsAsync(checkedOne));
        Assert.Equal(count - 2, await _app.WithDatabaseAsync(database => database.Ingredients.CountAsync(Token)));
        var line = Assert.Single(_app.Logs.Lines, line => line.Contains("Ingredient sweep", StringComparison.Ordinal));
        Assert.Contains("deleted 2 unused ingredients", line, StringComparison.Ordinal);
        Assert.DoesNotContain("wortels", line, StringComparison.Ordinal);
        Assert.Empty(await _app.WithDatabaseAsync(database => database.RemovedIngredients.ToListAsync(Token)));
    }

    [Fact]
    public async Task Sweep_ARecipeLine_KeepsIt()
    {
        await _app.AddRecipeUsingAsync(_member, "Soep", _unused, ["zout en peper."]);

        await StaysAsync();
    }

    [Fact]
    public async Task Sweep_AVariationChange_KeepsIt()
    {
        var rice = await CheckedAsync();
        var recipe = await _app.AddRecipeUsingAsync(_member, "Soep", rice, ["rice."]);
        await _app.AddVariationUsingAsync(recipe, _unused, "zout en peper.");

        await StaysAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sweep_AContributedChange_KeepsIt_AlsoAsTheCopyOfTheBaseLine(bool asCopy)
    {
        var rice = await CheckedAsync();
        var recipe = await _app.AddRecipeUsingAsync(_member, "Soep", rice, ["rice."]);
        await _app.AddContributionAsync(recipe, _member, asCopy ? _unused : rice, asCopy ? rice : _unused, "rice.", "rice.");

        await StaysAsync();
    }

    [Fact]
    public async Task Sweep_AFoodRule_KeepsIt()
    {
        await AddAsync(_ => new FoodRule { UserId = _member, Kind = FoodRuleKind.AvoidIngredient, IngredientId = _unused });

        await StaysAsync();
    }

    [Fact]
    public async Task Sweep_AGroupRule_KeepsIt()
    {
        var group = await GroupAsync();
        await AddAsync(_ => new GroupFoodRule { GroupId = group, Kind = FoodRuleKind.AvoidIngredient, IngredientId = _unused });

        await StaysAsync();
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task Sweep_ASwap_KeepsIt(bool from)
    {
        var rice = await CheckedAsync();
        await AddAsync(_ => new IngredientSwap { FromIngredientId = from ? _unused : rice, ToIngredientId = from ? rice : _unused });

        await StaysAsync();
    }

    [Fact]
    public async Task Sweep_AFrozenTick_KeepsIt()
    {
        var meal = await MealAsync();
        await AddAsync(_ => new PlannedMealFrozen { MealId = meal, IngredientId = _unused });

        await StaysAsync();
    }

    [Fact]
    public async Task Sweep_AMealGuestRule_KeepsIt()
    {
        var meal = await MealAsync();
        await AddAsync(_ => new PlannedMealGuestIngredient { MealId = meal, IngredientId = _unused });

        await StaysAsync();
    }

    [Fact]
    public async Task Sweep_AnAtHomeRow_KeepsIt()
    {
        await AddAsync(_ => new AtHomeRow { OwnerId = _member, IngredientId = _unused, Count = 1 });

        await StaysAsync();
    }

    [Fact]
    public async Task Sweep_ARemovalThatPointsAtIt_PointsAtNothing()
    {
        await AddAsync(_ => new RemovedIngredient { OldId = 999_999, NameNlNormalized = "zoutpeper", ReplacedById = _unused, RemovedAt = Now });

        await SweepAsync();

        Assert.False(await ExistsAsync(_unused));
        var removed = Assert.Single(await _app.WithDatabaseAsync(database => database.RemovedIngredients.ToListAsync(Token)));
        Assert.Null(removed.ReplacedById);
    }

    [Fact]
    public async Task Sweep_TheDatabaseFails_LogsAnError_AndDoesNotThrow()
    {
        await using var unmigrated = new AppFactory();

        await unmigrated.Services.GetRequiredService<UnusedIngredientSweepService>().SweepOnceAsync(Token);

        Assert.Single(unmigrated.Logs.Lines, line => line.Contains("Ingredient sweep failed", StringComparison.Ordinal));
    }

    private Task<int> GroupAsync() =>
        _app.WithDatabaseAsync(async database =>
        {
            var group = new Group { Name = "Thuis", CreatedAt = Now };
            database.Add(group);
            await database.SaveChangesAsync(Token);
            return group.Id;
        });

    private async Task<int> MealAsync()
    {
        var rice = await CheckedAsync();
        var recipe = await _app.AddRecipeUsingAsync(_member, "Soep", rice, ["rice."]);
        return await _app.WithDatabaseAsync(async database =>
        {
            var meal = new PlannedMeal { OwnerId = _member, RecipeId = recipe, Day = DateOnly.FromDateTime(Now), Days = 1, People = 2, Servings = 2, CreatedAt = Now };
            database.Add(meal);
            await database.SaveChangesAsync(Token);
            return meal.Id;
        });
    }
}

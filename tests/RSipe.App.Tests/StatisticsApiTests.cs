using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Offers;
using RSipe.Lib.Statistics;

namespace RSipe.App.Tests;

// GET /api/v1/statistics. Mia and Robin are in Mia's default group "Home". The test clock stands at 8 December 2026
// (WeekKit.Today), a Tuesday.
public sealed class StatisticsApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Robin = "robin@example.com";

    private readonly AppFactory _app = new()
    {
        LoginEnabled = true,
        Settings = new Dictionary<string, string?> { ["Offers:Enabled"] = "true" },
    };

    private HttpClient _mia = null!;
    private HttpClient _robin = null!;
    private int _miaId;
    private int _robinId;
    private int _home;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _robinId = await _app.AddMemberAsync("Robin", Robin);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _robin = _app.ClientWithSession(await _app.SignInAsync(Robin));
        _home = await WeekKit.CreateGroupAsync(_mia, "Home");
        await GroupKit.JoinAsync(_mia, _robin, _home, _robinId, Token);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task SignedOut_Gets401()
    {
        using var anonymous = _app.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(StatisticsPaths.Of(WeekKit.Today), Token)).StatusCode);
    }

    [Theory]
    [InlineData("", HttpStatusCode.BadRequest)]
    [InlineData("?today=8-12-2026", HttpStatusCode.BadRequest)]
    [InlineData("?today=2026-12-06", HttpStatusCode.BadRequest)]
    [InlineData("?today=2026-12-10", HttpStatusCode.BadRequest)]
    [InlineData("?today=2026-12-07", HttpStatusCode.OK)]
    [InlineData("?today=2026-12-09", HttpStatusCode.OK)]
    public async Task Today_MustLieWithinADayOfTheServersDay(string query, HttpStatusCode expected) =>
        Assert.Equal(expected, (await _mia.GetAsync(StatisticsPaths.Base + query, Token)).StatusCode);

    [Fact]
    public async Task OnlyTheAcceptedMembersOfTheDefaultGroupCount()
    {
        var invitedId = await _app.AddMemberAsync("Cleo", "cleo@example.com");
        Assert.Equal(HttpStatusCode.OK, (await GroupKit.InviteAsync(_mia, _home, invitedId, Token)).StatusCode);
        var formerId = await _app.AddMemberAsync("Dirk", "dirk@example.com");
        var former = _app.ClientWithSession(await _app.SignInAsync("dirk@example.com"));
        await GroupKit.JoinAsync(_mia, former, _home, formerId, Token);
        Assert.True((await former.DeleteAsync(GroupPaths.Mine(_home), Token)).IsSuccessStatusCode);
        var otherId = await _app.AddMemberAsync("Otto", "otto@example.com");
        var other = _app.ClientWithSession(await _app.SignInAsync("otto@example.com"));
        await GroupKit.JoinAsync(other, _mia, await WeekKit.CreateGroupAsync(other, "Friends"), _miaId, Token);
        var soup = await RecipeAsync("Soup");
        var stew = await RecipeAsync("Stew");
        await CookAsync(stew, invitedId, WeekKit.Today, 900);
        await CookAsync(stew, formerId, WeekKit.Today.AddDays(-1), 900);
        await CookAsync(stew, otherId, WeekKit.Today.AddDays(-2), 900);
        await CookAsync(soup, _miaId, WeekKit.Today, 100);
        await CookAsync(soup, _robinId, WeekKit.Today.AddDays(-1), 200);

        var numbers = await ReadAsync(_mia);

        Assert.Equal("Home", numbers.GroupName);
        Assert.Equal(2, numbers.People);
        Assert.Equal(2, numbers.MealsPerMonth.Sum());
        Assert.Equal(300, numbers.SavedCentsPerMonth!.Sum());
        Assert.Equal(soup, Assert.Single(numbers.MostCooked).Id);

        // A member without a group counts only themselves.
        await _app.AddMemberAsync("Sam", "sam@example.com");
        var alone = await ReadAsync(_app.ClientWithSession(await _app.SignInAsync("sam@example.com")));
        Assert.Null(alone.GroupName);
        Assert.Equal(1, alone.People);
        Assert.Equal(0, alone.MealsPerMonth.Sum());
    }

    [Fact]
    public async Task AMealCountsOnce_WithItsHighestAmount()
    {
        var samId = await _app.AddMemberAsync("Sam", "sam@example.com");
        await GroupKit.JoinAsync(_mia, _app.ClientWithSession(await _app.SignInAsync("sam@example.com")), _home, samId, Token);
        var soup = await RecipeAsync("Soup");
        await CookAsync(soup, _miaId, WeekKit.Today, 0);
        await CookAsync(soup, _robinId, WeekKit.Today, 300);
        await CookAsync(soup, samId, WeekKit.Today, 100);

        var numbers = await ReadAsync(_mia);

        Assert.Equal(1, numbers.MealsPerMonth[^1]);
        Assert.Equal(1, numbers.MealsPerWeek[^1]);
        Assert.Equal(300, numbers.SavedCentsPerMonth![^1]);
        Assert.Equal(1, Assert.Single(numbers.MostCooked).Times);
    }

    [Fact]
    public async Task AGroupmatesDraft_CountsButIsNotListed()
    {
        var draft = await _app.AddPlainRecipeAsync(_robinId, "Robin draft", published: false);
        await CookAsync(draft, _robinId, WeekKit.Today, 250);
        // A rating of a recipe that the caller may not see is not listed either.
        await RateAsync(draft, 5, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));

        var response = await _mia.GetStringAsync(StatisticsPaths.Of(WeekKit.Today), Token);
        var numbers = JsonSerializer.Deserialize(response, RSipeJsonContext.Default.CookingStatistics)!;

        Assert.Empty(numbers.MostCooked);
        Assert.Empty(numbers.BestRated);
        Assert.DoesNotContain("Robin draft", response, StringComparison.Ordinal);
        Assert.Equal(1, numbers.MealsPerMonth[^1]);
        Assert.Equal(250, numbers.SavedCentsPerMonth![^1]);
    }

    [Fact]
    public async Task Periods_HoldTheLast12MonthsAndWeeks()
    {
        var soup = await RecipeAsync("Soup");
        // This week's Monday, the Sunday before, the first Monday of the 12 weeks and the day before it, the first day
        // of the 12 months and the day before it.
        DateOnly[] days = [new(2026, 12, 7), new(2026, 12, 6), new(2026, 9, 21), new(2026, 9, 20), new(2026, 1, 1), new(2025, 12, 31)];
        foreach (var day in days)
        {
            await CookAsync(soup, _miaId, day, 100);
        }

        var numbers = await ReadAsync(_mia);

        Assert.Equal([1, 0, 0, 0, 0, 0, 0, 0, 2, 0, 0, 2], numbers.MealsPerMonth);
        Assert.Equal([1, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1, 1], numbers.MealsPerWeek);
        Assert.Equal(500, numbers.SavedCentsPerMonth!.Sum());
        Assert.Equal(5, Assert.Single(numbers.MostCooked).Times);
    }

    [Fact]
    public async Task Lists_HoldAtMostFive_AndBreakTies()
    {
        var ids = new Dictionary<char, int>();
        foreach (var name in "ABCDEFG")
        {
            ids[name] = await RecipeAsync($"Recipe {name}");
        }

        // A 3 times. B and C twice, C the last. D, E, F and G once, F the last and G the longest ago.
        (char Recipe, int Month, int Day)[] meals =
        [
            ('A', 10, 1), ('A', 10, 2), ('A', 10, 3), ('B', 11, 1), ('B', 11, 20), ('C', 11, 2), ('C', 11, 25),
            ('D', 12, 1), ('E', 12, 2), ('F', 12, 3), ('G', 11, 1),
        ];
        foreach (var (recipe, month, day) in meals)
        {
            await CookAsync(ids[recipe], _robinId, new DateOnly(2026, month, day), 0);
        }

        // Five stars for B (cooked the most of the three), then G (rated after D) and D.
        (char Recipe, int Stars, int RatedOn)[] ratings = [('D', 5, 1), ('G', 5, 5), ('B', 5, 1), ('A', 4, 1), ('C', 3, 1), ('E', 2, 1), ('F', 1, 1)];
        foreach (var (recipe, stars, ratedOn) in ratings)
        {
            await RateAsync(ids[recipe], stars, new DateTime(2026, 12, ratedOn, 0, 0, 0, DateTimeKind.Utc));
        }

        var numbers = await ReadAsync(_mia);

        Assert.Equal([ids['A'], ids['C'], ids['B'], ids['F'], ids['E']], numbers.MostCooked.Select(recipe => recipe.Id).ToArray());
        Assert.Equal([ids['B'], ids['G'], ids['D'], ids['A'], ids['C']], numbers.BestRated.Select(recipe => recipe.Id).ToArray());
        Assert.Equal([5, 5, 5, 4, 3], numbers.BestRated.Select(recipe => recipe.Stars).ToArray());
    }

    [Fact]
    public async Task BestRated_ShowsWithoutMeals_WithTheCallersOwnStars()
    {
        var soup = await RecipeAsync("Soup");
        await RateAsync(soup, 4, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));

        var mine = await ReadAsync(_mia);
        var groupmates = await ReadAsync(_robin);

        var rated = Assert.Single(mine.BestRated);
        Assert.Equal((soup, "Soup", 0, 4), (rated.Id, rated.Name, rated.Times, rated.Stars));
        Assert.Empty(mine.MostCooked);
        Assert.Empty(groupmates.BestRated);
    }

    [Fact]
    public async Task TheSwitchAndThePick_AreTheCallers()
    {
        var before = await ReadAsync(_mia);
        Assert.True(before.RememberOn);
        Assert.False(before.HasStores);

        Assert.True((await _mia.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [], [], null, false))).IsSuccessStatusCode);
        await _app.WithDatabaseAsync(database => database.Users.Where(user => user.Id == _miaId)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.StoreChains, StoreChains.Jumbo), Token));

        var after = await ReadAsync(_mia);
        Assert.False(after.RememberOn);
        Assert.True(after.HasStores);
    }

    [Fact]
    public async Task TheAnswer_HoldsSumsAndRecipesOnly()
    {
        var soup = await RecipeAsync("Soup");
        await CookAsync(soup, _robinId, WeekKit.Today, 100);
        await RateAsync(soup, 4, new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc));

        var response = await _mia.GetStringAsync(StatisticsPaths.Of(WeekKit.Today), Token);

        using var json = JsonDocument.Parse(response);
        Assert.Equal(
            ["bestRated", "groupName", "hasStores", "mealsPerMonth", "mealsPerWeek", "mostCooked", "people", "rememberOn", "savedCentsPerMonth"],
            Names(json.RootElement));
        foreach (var list in (string[])["mostCooked", "bestRated"])
        {
            Assert.Equal(
                ["id", "language", "name", "photoName", "stars", "times", "translatedName"],
                Names(Assert.Single(json.RootElement.GetProperty(list).EnumerateArray())));
        }

        Assert.DoesNotContain("Mia", response, StringComparison.Ordinal);
        Assert.DoesNotContain("Robin", response, StringComparison.Ordinal);
    }

    private static string[] Names(JsonElement element) => [.. element.EnumerateObject().Select(property => property.Name).Order(StringComparer.Ordinal)];

    private Task<int> RecipeAsync(string name) => _app.AddPlainRecipeAsync(_miaId, name);

    private Task<int> CookAsync(int recipe, int user, DateOnly day, int cents) =>
        _app.WithDatabaseAsync(async database =>
        {
            database.CookedMeals.Add(new CookedMeal { RecipeId = recipe, UserId = user, Day = day, SavedCents = cents });
            return await database.SaveChangesAsync(Token);
        });

    // Mia's rating.
    private Task<int> RateAsync(int recipe, int stars, DateTime updatedAt) =>
        _app.WithDatabaseAsync(async database =>
        {
            database.RecipeRatings.Add(new RecipeRating { RecipeId = recipe, UserId = _miaId, WouldMakeAgain = stars, UpdatedAt = updatedAt });
            return await database.SaveChangesAsync(Token);
        });

    private static async Task<CookingStatistics> ReadAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(StatisticsPaths.Of(WeekKit.Today), RSipeJsonContext.Default.CookingStatistics, Token))!;
}

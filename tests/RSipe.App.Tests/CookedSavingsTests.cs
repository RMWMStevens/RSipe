using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Offers;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;
using RSipe.Lib.Statistics;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

// The euros off a Cooked save keeps (docs/features/statistics.md). Mia and Robin are in the group "Home"; the recipe
// takes 300 g of courgette and 300 g of broccoli, so an offer of 1 euro off a 250 g pack takes 2 euros off each. The
// test clock stands at 8 December 2026 (WeekKit.Today), a Tuesday.
public sealed class CookedSavingsTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Robin = "robin@example.com";

    private readonly FakeOfferSource _source = new();
    private AppFactory _app = null!;
    private HttpClient _mia = null!;
    private HttpClient _robin = null!;
    private int _miaId;
    private int _robinId;
    private int _home;
    private RecipeDetails _recipe = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task StartAsync(bool enabled = true, string? offersFile = null)
    {
        var folder = Path.Combine(Path.GetTempPath(), $"rsipe-test-offers-{Guid.NewGuid():N}");
        if (offersFile is not null)
        {
            Directory.CreateDirectory(folder);
            await File.WriteAllTextAsync(Path.Combine(folder, "offers.json"), offersFile, Token);
        }

        _app = new AppFactory
        {
            LoginEnabled = true,
            OfferSource = _source,
            LogoSource = new FakeLogoSource(),
            OffersFolder = folder,
            Settings = new Dictionary<string, string?> { ["Offers:Enabled"] = enabled ? "true" : "false" },
        };
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _robinId = await _app.AddMemberAsync("Robin", Robin);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _robin = _app.ClientWithSession(await _app.SignInAsync(Robin));
        _home = await WeekKit.CreateGroupAsync(_mia, "Home");
        await GroupKit.JoinAsync(_mia, _robin, _home, _robinId, Token);
        _recipe = await CreateRecipeAsync();
    }

    [Fact]
    public async Task Save_CountsTheStoresOfEveryoneWhoAte_AndKeepsTheWholeAmountOnEachRow()
    {
        await StartAsync();
        await PickAsync(_mia, StoreChains.Jumbo);
        await PickAsync(_robin, StoreChains.Lidl);
        _source.Answers[("lidl", 1)] = FakeOfferSource.Page(FakeOfferSource.Row("lidl", "Broccoli"));
        _source.Answers[("jumbo", 1)] = FakeOfferSource.Page(FakeOfferSource.Row("jumbo", "Courgette"));
        await FetchAsync();

        var both = await SaveAsync(WeekKit.Today, _miaId, _robinId);
        await SaveAsync(WeekKit.Today.AddDays(-1), _miaId);

        Assert.Equal([400, 400, 200], await StoredCentsAsync());
        Assert.Equal(600, (await StatisticsAsync()).SavedCentsPerMonth![^1]);

        // Undo takes the amount with the rows.
        Assert.True((await _mia.DeleteAsync(RecipePaths.Cooked(_recipe.Id) + "?rows=" + string.Join(',', both.Added), Token)).IsSuccessStatusCode);
        Assert.Equal(200, (await StatisticsAsync()).SavedCentsPerMonth![^1]);
    }

    [Fact]
    public async Task Save_WithoutAPick_Keeps0()
    {
        await StartAsync();
        _source.Answers[("jumbo", 1)] = FakeOfferSource.Page(FakeOfferSource.Row("jumbo", "Courgette"));
        await FetchAsync();

        await SaveAsync(WeekKit.Today, _miaId);

        Assert.Equal([0], await StoredCentsAsync());
    }

    [Fact]
    public async Task Save_AndStatistics_LogNoAmount()
    {
        await StartAsync();
        await PickAsync(_mia, StoreChains.Jumbo);
        // 2 packs of 21.57 off each: 4314 cents, a number nothing else logs.
        _source.Answers[("jumbo", 1)] = FakeOfferSource.Page(FakeOfferSource.Row("jumbo", "Courgette", price: 1.00m, normal: 22.57m));
        await FetchAsync();

        await SaveAsync(WeekKit.Today, _miaId);
        await StatisticsAsync();

        Assert.Equal([4314], await StoredCentsAsync());
        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains("4314", StringComparison.Ordinal)
            || line.Contains("43.14", StringComparison.Ordinal) || line.Contains("43,14", StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("not json")]
    // Reads, but the sum cannot walk it.
    [InlineData("""{"version":1,"chains":null}""")]
    public async Task Save_WithABrokenOffersFile_StillSaves_With0(string file)
    {
        await StartAsync(offersFile: file);
        await PickAsync(_mia, StoreChains.Jumbo);

        await SaveAsync(WeekKit.Today, _miaId);

        Assert.Equal([0], await StoredCentsAsync());
    }

    [Fact]
    public async Task OffersOff_NothingIsWorkedOut_AndTheStatisticsHaveNoAmounts()
    {
        await StartAsync(enabled: false);
        // The route of the pick is gone with the feature, so the database takes it.
        await _app.WithDatabaseAsync(database => database.Users.Where(user => user.Id == _miaId)
            .ExecuteUpdateAsync(set => set.SetProperty(user => user.StoreChains, StoreChains.Jumbo), Token));
        await SeedCourgetteOfferAsync(WeekKit.Today, WeekKit.Today);

        await SaveAsync(WeekKit.Today, _miaId);

        Assert.Equal([0], await StoredCentsAsync());
        Assert.Null((await StatisticsAsync()).SavedCentsPerMonth);
    }

    // The offer ran on Saturday 5 December only; the meal is cooked on Tuesday the 8th.
    [Theory]
    // The shopping days of the default group count, before the saver's own.
    [InlineData(ShoppingDays.Saturday, ShoppingDays.Tuesday, true, 200)]
    [InlineData(ShoppingDays.Tuesday, ShoppingDays.Saturday, true, 0)]
    // Without a default group the saver's own.
    [InlineData(ShoppingDays.Tuesday, ShoppingDays.Saturday, false, 200)]
    // Without shopping days the cooked day.
    [InlineData(ShoppingDays.None, ShoppingDays.None, true, 0)]
    public async Task Save_CountsTheOffersOfTheBuyingDay(ShoppingDays group, ShoppingDays own, bool hasDefaultGroup, int expected)
    {
        await StartAsync();
        await PickAsync(_mia, StoreChains.Jumbo);
        await _app.WithDatabaseAsync(async database =>
        {
            await database.Groups.ExecuteUpdateAsync(set => set.SetProperty(row => row.ShoppingDays, group), Token);
            return await database.Users.Where(user => user.Id == _miaId).ExecuteUpdateAsync(set => set
                .SetProperty(user => user.ShoppingDays, own)
                .SetProperty(user => user.DefaultGroupId, hasDefaultGroup ? _home : (int?)null), Token);
        });
        await SeedCourgetteOfferAsync(new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 5));

        await SaveAsync(WeekKit.Today, _miaId);

        Assert.Equal([expected], await StoredCentsAsync());
    }

    [Fact]
    public async Task Save_CountsAPastOffer_ThatTheOffersPageNoLongerShows()
    {
        await StartAsync();
        await PickAsync(_mia, StoreChains.Jumbo);
        _source.Answers[("jumbo", 1)] = FakeOfferSource.Page(FakeOfferSource.Row("jumbo", "Courgette") with { ValidUntil = WeekKit.Today });
        await FetchAsync();
        _app.Clock.Advance(TimeSpan.FromDays(2));
        _source.Answers[("jumbo", 1)] = FakeOfferSource.Page(FakeOfferSource.Row("jumbo", "Courgette soep") with { ValidUntil = null });
        await FetchAsync();

        var page = await _mia.GetFromJsonAsync(OfferPaths.Base, RSipeJsonContext.Default.OffersPageResponse, Token);
        await SaveAsync(WeekKit.Today, _miaId);

        Assert.Empty(page!.Recipes);
        Assert.Equal([200], await StoredCentsAsync());
    }

    private async Task<RecipeDetails> CreateRecipeAsync()
    {
        var recipe = await RecipeApiKit.CreateAsync(_mia, new RecipeSave(
            "Courgette with broccoli", null, RecipeTypes.Dinner, 2, YieldUnit.People, 20, StepLayout.OneList, SourceKind.Own,
            null, null, null, 0,
            [
                new RecipeIngredientSave(300, Unit.Gram, null, "courgette", "nl", null, null, false),
                new RecipeIngredientSave(300, Unit.Gram, null, "broccoli", "nl", null, null, false),
            ],
            [new RecipeStep("Cook the courgette with the broccoli.", 10, false)]));
        Assert.Equal(HttpStatusCode.OK, (await RecipeApiKit.PublishAsync(_mia, recipe.Id)).StatusCode);
        return recipe;
    }

    // Every chain answers with a row that matches no ingredient, but for the chains a test gave an answer.
    private async Task FetchAsync()
    {
        foreach (var chain in StoreChainList.All)
        {
            _source.Answers.TryAdd((chain.Key, 1), FakeOfferSource.Page(FakeOfferSource.Row(chain.Key, "Courgette soep")));
        }

        var fetch = _app.Services.GetRequiredService<OffersFetchService>();
        fetch.RequestDelay = TimeSpan.Zero;
        fetch.LogoInterval = TimeSpan.Zero;
        Assert.Empty(await fetch.RunOnceAsync(null, Token));
    }

    // Straight into the snapshot: a fetch keeps only offers that run on the day of the fetch.
    private async Task SeedCourgetteOfferAsync(DateOnly from, DateOnly until)
    {
        var courgette = await _app.IngredientIdAsync("courgette");
        var deal = new OfferDeal("jumbo", "p1", "Courgette", 1.50m, 2.50m, null, null, null, 250, OfferPackUnit.Gram, from, until);
        _app.Services.GetRequiredService<OfferSnapshot>().Replace(
            new ChainSnapshot("jumbo", _app.Clock.GetUtcNow().UtcDateTime, Down: false, [new MatchedOffer(courgette, deal)]));
    }

    private static async Task PickAsync(HttpClient client, StoreChains picked) =>
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutAsJsonAsync(OfferPaths.Stores, new StorePick(picked), Token)).StatusCode);

    private async Task<CookedSaved> SaveAsync(DateOnly day, params int[] people)
    {
        var response = await _mia.PutAsJsonAsync(RecipePaths.Cooked(_recipe.Id), new CookedSave(day, people), RSipeJsonContext.Default.CookedSave, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.CookedSaved, Token))!;
    }

    private Task<List<int>> StoredCentsAsync() =>
        _app.WithDatabaseAsync(database => database.CookedMeals.OrderBy(row => row.Id).Select(row => row.SavedCents).ToListAsync(Token));

    // On the device's day, which is the test clock's.
    private async Task<CookingStatistics> StatisticsAsync() =>
        (await _mia.GetFromJsonAsync(StatisticsPaths.Of(DateOnly.FromDateTime(_app.Clock.GetUtcNow().UtcDateTime)),
            RSipeJsonContext.Default.CookingStatistics, Token))!;
}

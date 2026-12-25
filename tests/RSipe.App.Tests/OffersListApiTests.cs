using System.Net;
using System.Net.Http.Json;
using System.Text;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Offers;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;

namespace RSipe.App.Tests;

// The offers of the lines of a shopping list. The test clock reads Tuesday 2026-12-08; every offer is made up.
public sealed class OffersListApiTests : IAsyncLifetime
{
    private static readonly DateOnly Today = new(2026, 12, 8);

    private readonly FakeOfferSource _source = new();
    private AppFactory _app = null!;
    private HttpClient _mia = null!;
    private int _courgette;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        _app = new AppFactory
        {
            LoginEnabled = true,
            OfferSource = _source,
            LogoSource = new FakeLogoSource(),
            Settings = new Dictionary<string, string?> { ["Offers:Enabled"] = "true" },
        };
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", "mia@example.com");
        _mia = _app.ClientWithSession(await _app.SignInAsync("mia@example.com"));
        _courgette = await _app.IngredientIdAsync("courgette");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task List_NamesTheStoreThatCostsLeastForTheTotal_OverTheMembersStores()
    {
        await FetchAsync(Deal("jumbo", 1.50m), Deal("lidl", 1.00m));
        await PutPickAsync(StoreChains.Jumbo | StoreChains.Lidl);

        var line = Assert.Single(await AskAsync(Line(300)));

        Assert.Equal((_courgette, "Lidl", 1.00m, 2.50m), (line.IngredientId, line.ChainName, line.Price, line.NormalPrice));

        await PutPickAsync(StoreChains.Jumbo);
        Assert.Equal("Jumbo", Assert.Single(await AskAsync(Line(300))).ChainName);

        await PutPickAsync(StoreChains.None);
        Assert.Empty(await AskAsync(Line(300)));
    }

    [Fact]
    public async Task List_NamesOnlyAMainIngredient_OnTheLinesTotal()
    {
        await FetchAsync(Deal("jumbo"));
        await PutPickAsync(StoreChains.Jumbo);

        Assert.Empty(await AskAsync(Line(30)));
        Assert.Single(await AskAsync(Line(60)));
        Assert.Empty(await AskAsync(new OffersListLine(_courgette, [new ShoppingAmount(2, Unit.Tablespoon)], null)));
        // Spoons beside a main amount do not take the name away.
        Assert.Single(await AskAsync(new OffersListLine(
            _courgette, [new ShoppingAmount(300, Unit.Gram), new ShoppingAmount(2, Unit.Tablespoon)], null)));
    }

    [Fact]
    public async Task List_TwoRecipesOf30Grams_Make60AndGetAName()
    {
        await FetchAsync(Deal("jumbo"));
        await PutPickAsync(StoreChains.Jumbo);
        var first = await CreateRecipeAsync("Courgette one");
        var second = await CreateRecipeAsync("Courgette two");

        var sum = ShoppingSum.Of([Shown(first), Shown(second)], new HashSet<int>(), "en");
        var request = OffersListRequest.Of(sum.Lines, [new ShoppingPick(first.Id, 2), new ShoppingPick(second.Id, 2)]);

        Assert.Single(await AskAsync([.. request.Lines]));
    }

    [Theory]
    // The offer runs through Monday the 14th.
    [InlineData(13, true)]
    [InlineData(14, true)]
    [InlineData(15, false)]
    public async Task List_AnOfferThatEndsBeforeTheShoppingDay_DoesNotCount(int day, bool named)
    {
        await FetchAsync(Deal("jumbo"));
        await PutPickAsync(StoreChains.Jumbo);

        var lines = await AskAsync(Line(300, new DateOnly(2026, 12, day)));

        Assert.Equal(named ? 1 : 0, lines.Length);
    }

    [Fact]
    public async Task List_ADayBeforeTodayCountsAsToday_AndAnotherStoreThatStillRunsIsNamed()
    {
        await FetchAsync(Deal("lidl", 1.00m, Today.AddDays(1)), Deal("jumbo", 1.50m, Today.AddDays(6)));
        await PutPickAsync(StoreChains.Jumbo | StoreChains.Lidl);

        Assert.Equal("Lidl", Assert.Single(await AskAsync(Line(300, Today.AddDays(-3)))).ChainName);
        Assert.Equal("Jumbo", Assert.Single(await AskAsync(Line(300, Today.AddDays(2)))).ChainName);
    }

    [Fact]
    public async Task List_AnOfferWithoutALastDay_CountsOnlyForToday()
    {
        await FetchAsync(Deal("jumbo") with { ValidUntil = null });
        await PutPickAsync(StoreChains.Jumbo);

        Assert.Single(await AskAsync(Line(300)));
        Assert.Single(await AskAsync(Line(300, Today)));
        Assert.Empty(await AskAsync(Line(300, Today.AddDays(1))));
    }

    [Fact]
    public async Task List_FeatureOff404_Anonymous401_AndABodyThatIsNotValid400()
    {
        await using var off = new AppFactory { LoginEnabled = true, OfferSource = new FakeOfferSource(), LogoSource = new FakeLogoSource() };
        await off.MigrateDatabaseAsync(Token);
        await off.AddMemberAsync("Mia", "mia@example.com");
        var client = off.ClientWithSession(await off.SignInAsync("mia@example.com"));
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(client, new OffersListRequest([Line(300)]))).StatusCode);

        using var anonymous = _app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await PostAsync(anonymous, new OffersListRequest([Line(300)]))).StatusCode);

        foreach (var body in new[] { "nonsense", "{}", "{\"lines\":[null]}" })
        {
            var answer = await _mia.PostAsync(OfferPaths.List, new StringContent(body, Encoding.UTF8, "application/json"), Token);
            Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode);
        }

        var tooMany = new OffersListRequest([.. Enumerable.Range(1, OffersListRequest.LinesMax + 1).Select(id => Line(300) with { IngredientId = id })]);
        Assert.Equal(HttpStatusCode.BadRequest, (await PostAsync(_mia, tooMany)).StatusCode);
    }

    [Fact]
    public async Task List_LogsNothingOfTheLinesTheProductOrThePrice()
    {
        await FetchAsync(Deal("jumbo", 1.37m));
        await PutPickAsync(StoreChains.Jumbo);

        // The fetch logs its own lines first; only the calls' lines are read.
        var before = _app.Logs.Lines.Count;

        Assert.Single(await AskAsync(Line(31789)));
        await PostAsync(_mia, new OffersListRequest([Line(31789), Line(31789)]));

        var lines = _app.Logs.Lines.Skip(before).ToList();
        foreach (var secret in new[] { "courgette", "31789", "1.37", "1,37" })
        {
            Assert.DoesNotContain(lines, line => line.Contains(secret, StringComparison.OrdinalIgnoreCase));
        }

        Assert.Contains(lines, line => line.Contains("Offers: call rejected, the shopping list is not valid", StringComparison.Ordinal));
    }

    private static OfferProductRow Deal(string chain, decimal price = 1.50m, DateOnly? until = null) =>
        FakeOfferSource.Row(chain, "Courgette", price: price) with { ValidUntil = until ?? new DateOnly(2026, 12, 14) };

    private OffersListLine Line(decimal grams, DateOnly? day = null) => new(_courgette, [new ShoppingAmount(grams, Unit.Gram)], day);

    private static ShoppingRecipe Shown(RecipeDetails recipe) => new(recipe, 2, RecipeVariations.Apply(recipe, RecipeVariations.Original, "en"));

    private async Task<RecipeDetails> CreateRecipeAsync(string name) =>
        await RecipeApiKit.CreateAsync(_mia, new RecipeSave(
            name, null, RecipeTypes.Dinner, 2, YieldUnit.People, 20, StepLayout.OneList, SourceKind.Own, null, null, null, 0,
            [new RecipeIngredientSave(30, Unit.Gram, null, "courgette", "nl", null, null, false)],
            [new RecipeStep("Cook the courgette.", 10, false)]));

    // Every chain answers, the given ones with their row; the others with a row that matches no ingredient.
    private async Task FetchAsync(params OfferProductRow[] rows)
    {
        foreach (var chain in StoreChainList.All)
        {
            var own = rows.Where(row => row.Retailer == chain.Key).ToArray();
            _source.Answers[(chain.Key, 1)] = FakeOfferSource.Page(own.Length > 0 ? own : [FakeOfferSource.Row(chain.Key, "Courgette soep")]);
        }

        var fetch = _app.Services.GetRequiredService<OffersFetchService>();
        fetch.RequestDelay = TimeSpan.Zero;
        fetch.LogoInterval = TimeSpan.Zero;
        Assert.Empty(await fetch.RunOnceAsync(null, Token));
    }

    private async Task PutPickAsync(StoreChains picked) =>
        Assert.Equal(HttpStatusCode.NoContent, (await _mia.PutAsJsonAsync(OfferPaths.Stores, new StorePick(picked), Token)).StatusCode);

    private static Task<HttpResponseMessage> PostAsync(HttpClient client, OffersListRequest request) =>
        client.PostAsJsonAsync(OfferPaths.List, request, RSipeJsonContext.Default.OffersListRequest, Token);

    private async Task<RecipeOfferLine[]> AskAsync(params OffersListLine[] lines)
    {
        var answer = await PostAsync(_mia, new OffersListRequest(lines));
        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        return (await answer.Content.ReadFromJsonAsync(RSipeJsonContext.Default.RecipeOffersResponse, Token))!.Lines;
    }
}

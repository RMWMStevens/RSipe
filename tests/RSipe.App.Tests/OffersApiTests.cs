using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Offers;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

// The offers API: the off switch, the store pick, the page with its sums, the recipe block, and the logo route.
public sealed class OffersApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";

    private readonly FakeOfferSource _source = new();
    private AppFactory _app = null!;
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;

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
        await _app.AddMemberAsync("Mia", Mia);
        await _app.AddMemberAsync("Bas", Bas);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _bas = _app.ClientWithSession(await _app.SignInAsync(Bas));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task Disabled_EveryRouteAnswers404_AndNothingIsFetched()
    {
        var source = new FakeOfferSource();
        await using var app = new AppFactory { LoginEnabled = true, OfferSource = source, LogoSource = new FakeLogoSource() };
        await app.MigrateDatabaseAsync(Token);
        await app.AddMemberAsync("Mia", Mia);
        var client = app.ClientWithSession(await app.SignInAsync(Mia));

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(OfferPaths.Base, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(OfferPaths.Stores, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.PutAsJsonAsync(OfferPaths.Stores, new StorePick(StoreChains.Jumbo), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(OfferPaths.Logo("jumbo"), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(OfferPaths.RecipeOffers(1), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(OfferPaths.WeekLine, Token)).StatusCode);

        var fetch = app.Services.GetRequiredService<OffersFetchService>();
        fetch.RequestDelay = TimeSpan.Zero;
        fetch.LogoInterval = TimeSpan.Zero;
        Assert.Empty(await fetch.RunOnceAsync(null, Token));
        Assert.Empty(source.Calls);
    }

    [Fact]
    public async Task Anonymous_Gets401()
    {
        using var anonymous = _app.CreateClient();
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(OfferPaths.Base, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(OfferPaths.Logo("jumbo"), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(OfferPaths.WeekLine, Token)).StatusCode);
    }

    [Fact]
    public async Task Pick_SavedOnEachTap_AndUnknownBitsRefused()
    {
        Assert.Equal(StoreChains.None, (await ReadPickAsync()).Picked);

        Assert.Equal(HttpStatusCode.NoContent, (await PutPickAsync(StoreChains.Jumbo | StoreChains.Lidl)).StatusCode);
        Assert.Equal(StoreChains.Jumbo | StoreChains.Lidl, (await ReadPickAsync()).Picked);

        Assert.Equal(HttpStatusCode.BadRequest, (await PutPickAsync((StoreChains)(1 << 20))).StatusCode);
        Assert.Equal(StoreChains.Jumbo | StoreChains.Lidl, (await ReadPickAsync()).Picked);
    }

    [Fact]
    public async Task Pick_ClearedWhenTheMemberLeaves()
    {
        await PutPickAsync(StoreChains.Jumbo);
        Assert.True((await _mia.DeleteAsync(AccountPaths.Me, Token)).IsSuccessStatusCode);

        var stored = await _app.WithDatabaseAsync(async database =>
            await database.Users.Where(user => user.Email == null && user.DisplayName == "").Select(user => user.StoreChains).SingleAsync(Token));
        Assert.Equal(StoreChains.None, stored);
    }

    [Fact]
    public async Task Page_WithoutAPick_OpensOnTheChains()
    {
        var page = await ReadPageAsync();

        Assert.Equal(StoreChains.None, page.Picked);
        Assert.Empty(page.Recipes);
        Assert.Equal(16, page.Chains.Length);
        // A screen reader says the name: of the tile, and of the logo in the top row.
        Assert.All(page.Chains, chain => Assert.False(string.IsNullOrWhiteSpace(chain.Name)));
        Assert.False(page.Fresh);
    }

    [Fact]
    public async Task Page_AnEatingPickTheMemberMayNotMake_Gets404()
    {
        await PutPickAsync(StoreChains.Jumbo);

        var answer = await _mia.GetAsync(OfferPaths.Base + EatingPick.AddTo("", EatingPick.Group(999999)), Token);

        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
    }

    [Fact]
    public async Task Page_ListsTheStartScreenRecipes_WithTheEurosOff()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram), ("knoflook", 2m, Unit.Piece));
        await CreateRecipeAsync("Courgette draft", published: false, ("courgette", 500m, Unit.Gram));
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);

        var page = await ReadPageAsync();

        Assert.Equal(StoreChains.Jumbo, page.Picked);
        Assert.True(page.Fresh);
        var card = Assert.Single(page.Recipes);
        Assert.Equal(pasta.Id, card.Id);
        var sum = Assert.Single(page.Sums);
        Assert.Equal(pasta.Id, sum.RecipeId);
        Assert.Equal(1, sum.Count);
        // 300 g over packs of 250 g is 2 packs; 2 x (2.50 - 1.50) = 2.00 off. The garlic weighs under 50 g and does not count.
        Assert.Equal(2.00m, sum.EurosOff);
    }

    [Fact]
    public async Task Page_MostEurosOffFirst()
    {
        var small = await CreateRecipeAsync("Small courgette dish", published: true, ("courgette", 100m, Unit.Gram));
        var large = await CreateRecipeAsync("Large courgette dish", published: true, ("courgette", 600m, Unit.Gram));
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);

        var page = await ReadPageAsync();

        Assert.Equal([large.Id, small.Id], page.Recipes.Select(recipe => recipe.Id).ToArray());
        Assert.Equal([3.00m, 1.00m], page.Sums.Select(sum => sum.EurosOff).ToArray());
    }

    [Fact]
    public async Task Page_NoRecipeThatBreaksTheMembersFoodRules()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        var ingredients = await RecipeApiKit.IngredientsAsync(_mia);
        var courgette = ingredients.Single(ingredient => ingredient.NameNl == "courgette");
        Assert.True((await _mia.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [courgette.Id], []))).IsSuccessStatusCode);
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);

        var page = await ReadPageAsync();

        Assert.Empty(page.Recipes);
        Assert.DoesNotContain(page.Recipes, recipe => recipe.Id == pasta.Id);
    }

    [Fact]
    public async Task Page_NoRecipeSpicierThanTheMembersLimit()
    {
        var hot = await CreateRecipeAsync("Hot courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        var mild = await CreateRecipeAsync("Mild courgette salad", published: true, ("courgette", 300m, Unit.Gram));
        await _app.WithDatabaseAsync(database => database.Recipes.Where(recipe => recipe.Id == hot.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(recipe => recipe.Spice, RecipeSpice.Hot), Token));
        await _app.WithDatabaseAsync(database => database.Recipes.Where(recipe => recipe.Id == mild.Id)
            .ExecuteUpdateAsync(set => set.SetProperty(recipe => recipe.Spice, RecipeSpice.Mild), Token));
        Assert.True((await _mia.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [], [], SpiceMax: RecipeSpice.Mild))).IsSuccessStatusCode);
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);

        var page = await ReadPageAsync();

        Assert.Equal(mild.Id, Assert.Single(page.Recipes).Id);
    }

    [Fact]
    public async Task Page_StaleOffers_AreNotShown()
    {
        await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);
        _app.Clock.Advance(TimeSpan.FromHours(25));

        var page = await ReadPageAsync();

        Assert.False(page.Fresh);
        Assert.Empty(page.Recipes);
    }

    [Fact]
    public async Task RecipeOffers_GivesTheBlock_AndAStrangerGets404ForADraft()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        var draft = await CreateRecipeAsync("Courgette draft", published: false, ("courgette", 500m, Unit.Gram));
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);

        var answer = await _mia.GetFromJsonAsync(OfferPaths.RecipeOffers(pasta.Id), RSipeJsonContext.Default.RecipeOffersResponse, Token);
        Assert.NotNull(answer);
        Assert.True(answer.Fresh);
        var line = Assert.Single(answer.Lines);
        Assert.Equal(pasta.Ingredients[0].Ingredient.Id, line.IngredientId);
        Assert.Equal("Jumbo", line.ChainName);
        Assert.Equal("Courgette", line.ProductName);
        Assert.Equal(1.50m, line.Price);
        Assert.Equal(2.50m, line.NormalPrice);
        Assert.Equal(new DateOnly(2026, 12, 14), line.LastDay);

        Assert.Equal(HttpStatusCode.NotFound, (await _bas.GetAsync(OfferPaths.RecipeOffers(draft.Id), Token)).StatusCode);
    }

    [Fact]
    public async Task Logo_UnknownChainOrNoFile_404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _mia.GetAsync(OfferPaths.Logo("nonsense"), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _mia.GetAsync(OfferPaths.Logo("jumbo"), Token)).StatusCode);
    }

    [Fact]
    public async Task WeekLine_WithoutAPick_NoLine()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        await WeekKit.AddAsync(_mia, WeekKit.Request(null, pasta.Id));
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));

        var line = await ReadWeekLineAsync();

        Assert.Null(line.EndsOn);
    }

    [Fact]
    public async Task WeekLine_WithoutMeals_NoLine()
    {
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);

        var line = await ReadWeekLineAsync();

        Assert.Null(line.EndsOn);
    }

    [Fact]
    public async Task WeekLine_APlannedRecipeOnOffer_GivesTheEndDate()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        await WeekKit.AddAsync(_mia, WeekKit.Request(null, pasta.Id));
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);

        var line = await ReadWeekLineAsync();

        Assert.Equal(new DateOnly(2026, 12, 14), line.EndsOn);
    }

    [Fact]
    public async Task WeekLine_AMealCookedEarlierThatCoversToday_DoesNotCount()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        // Cooked 3 days before today, covering 5 days: today is day 4 of the meal. Its ingredients are already
        // bought, as the page's own shopping logic leaves the meal out too.
        await WeekKit.AddAsync(_mia, WeekKit.Request(null, pasta.Id, WeekKit.Today.AddDays(-3), days: 5));
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);

        var line = await ReadWeekLineAsync();

        Assert.Null(line.EndsOn);
    }

    [Fact]
    public async Task WeekLine_AMealThatEndedBeforeToday_DoesNotCount()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        // Cooked 7 days before today, covering 3 days: it ended 5 days before today.
        await WeekKit.AddAsync(_mia, WeekKit.Request(null, pasta.Id, WeekKit.Today.AddDays(-7), days: 3));
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);

        var line = await ReadWeekLineAsync();

        Assert.Null(line.EndsOn);
    }

    [Fact]
    public async Task WeekLine_TheLastDayOfTheRange_CountsAndTheDayAfterDoesNot()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        var broccoli = await CreateRecipeAsync("Broccoli dish", published: true, ("broccoli", 300m, Unit.Gram));
        // The range is today to today + 6: the meal on day 6 counts, the one on day 7 does not.
        await WeekKit.AddAsync(_mia, WeekKit.Request(null, pasta.Id, WeekKit.Today.AddDays(6)));
        await WeekKit.AddAsync(_mia, WeekKit.Request(null, broccoli.Id, WeekKit.Today.AddDays(7)));
        await FetchOffersAsync(
            FakeOfferSource.Row("jumbo", "Courgette", "p1") with { ValidUntil = new DateOnly(2026, 12, 14) },
            FakeOfferSource.Row("jumbo", "Broccoli", "p2") with { ValidUntil = new DateOnly(2026, 12, 10) });
        await PutPickAsync(StoreChains.Jumbo);

        var line = await ReadWeekLineAsync();

        // Only the day-6 meal counts: the day-7 meal's earlier end date must not pull the line back.
        Assert.Equal(new DateOnly(2026, 12, 14), line.EndsOn);
    }

    [Fact]
    public async Task WeekLine_ARecipeThatWentBackToDraft_DoesNotCount()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        await WeekKit.AddAsync(_mia, WeekKit.Request(null, pasta.Id));
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);
        // No route takes a published recipe back to draft; the database does, as FreezerReminderTests does.
        await _app.WithDatabaseAsync(database => database.Recipes
            .ExecuteUpdateAsync(set => set.SetProperty(recipe => recipe.PublishedAt, (DateTime?)null), Token));

        var line = await ReadWeekLineAsync();

        Assert.Null(line.EndsOn);
    }

    [Fact]
    public async Task WeekLine_TheChosenOffersEndDate_IsUsed()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        var salad = await CreateRecipeAsync("Courgette salad", published: true, ("courgette", 150m, Unit.Gram));
        await WeekKit.AddAsync(_mia, WeekKit.Request(null, pasta.Id));
        await WeekKit.AddAsync(_mia, WeekKit.Request(null, salad.Id, WeekKit.Today.AddDays(1)));
        // Two chains with courgette offers: jumbo's is cheaper (it wins per recipe), lidl's ends earlier.
        // The line names the end date of the offers the app would show: jumbo's.
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette") with { ValidUntil = new DateOnly(2026, 12, 14) });
        _source.Answers[("lidl", 1)] = FakeOfferSource.Page(FakeOfferSource.Row("lidl", "Courgette") with { ValidUntil = new DateOnly(2026, 12, 11), Price = 2.00m });
        var fetch = _app.Services.GetRequiredService<OffersFetchService>();
        fetch.RequestDelay = TimeSpan.Zero;
        fetch.LogoInterval = TimeSpan.Zero;
        Assert.Empty(await fetch.RunOnceAsync(null, Token));
        await PutPickAsync(StoreChains.Jumbo | StoreChains.Lidl);

        var line = await ReadWeekLineAsync();

        Assert.Equal(new DateOnly(2026, 12, 14), line.EndsOn);
    }

    [Fact]
    public async Task WeekLine_TwoIngredientsOnOffer_TheEarliestEndDateWins()
    {
        var dish = await CreateRecipeAsync("Courgette with broccoli", published: true, ("courgette", 300m, Unit.Gram), ("broccoli", 300m, Unit.Gram));
        await WeekKit.AddAsync(_mia, WeekKit.Request(null, dish.Id));
        await FetchOffersAsync(
            FakeOfferSource.Row("jumbo", "Courgette", "p1") with { ValidUntil = new DateOnly(2026, 12, 14) },
            FakeOfferSource.Row("jumbo", "Broccoli", "p2") with { ValidUntil = new DateOnly(2026, 12, 11) });
        await PutPickAsync(StoreChains.Jumbo);

        var line = await ReadWeekLineAsync();

        Assert.Equal(new DateOnly(2026, 12, 11), line.EndsOn);
    }

    [Fact]
    public async Task WeekLine_AnOfferWithoutAnEndDate_GivesNoLine()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        await WeekKit.AddAsync(_mia, WeekKit.Request(null, pasta.Id));
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette") with { ValidUntil = null });
        await PutPickAsync(StoreChains.Jumbo);

        var line = await ReadWeekLineAsync();

        Assert.Null(line.EndsOn);
    }

    [Fact]
    public async Task WeekLine_StaleOffers_NoLine()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        // Planned two days out: after the clock moves, the meal still lies in the read range and the offer still
        // runs (until 14 Dec), so only the offer's age can remove the line.
        await WeekKit.AddAsync(_mia, WeekKit.Request(null, pasta.Id, WeekKit.Today.AddDays(2)));
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);
        _app.Clock.Advance(TimeSpan.FromHours(25));

        var line = await ReadWeekLineAsync();

        Assert.Null(line.EndsOn);
    }

    [Fact]
    public async Task WeekLine_AGroupTheCallerIsNotIn_Gets404()
    {
        var group = await WeekKit.CreateGroupAsync(_bas, "Bas and friends");
        await PutPickAsync(StoreChains.Jumbo);

        var answer = await _mia.GetAsync(OfferPaths.WeekLineOf(group), Token);

        Assert.Equal(HttpStatusCode.NotFound, answer.StatusCode);
    }

    [Fact]
    public async Task WeekLine_AGroupTheCallerIsIn_GivesTheLine()
    {
        var pasta = await CreateRecipeAsync("Courgette pasta", published: true, ("courgette", 300m, Unit.Gram));
        var group = await WeekKit.CreateGroupAsync(_mia, "Mia and friends");
        await WeekKit.AddAsync(_mia, WeekKit.Request(group, pasta.Id));
        await FetchOffersAsync(FakeOfferSource.Row("jumbo", "Courgette"));
        await PutPickAsync(StoreChains.Jumbo);

        var line = await ReadWeekLineAsync(group);

        Assert.Equal(new DateOnly(2026, 12, 14), line.EndsOn);
    }

    private async Task<RecipeDetails> CreateRecipeAsync(string name, bool published, params (string Ingredient, decimal Amount, Unit Unit)[] lines)
    {
        var save = new RecipeSave(
            name,
            null,
            RecipeTypes.Dinner,
            2,
            YieldUnit.People,
            20,
            StepLayout.OneList,
            SourceKind.Own,
            null,
            null,
            null,
            0,
            [.. lines.Select(line => new RecipeIngredientSave(line.Amount, line.Unit, null, line.Ingredient, "nl", null, null, false))],
            // The step names every line: a publish refuses an ingredient no step covers.
            [new RecipeStep($"Cook the {string.Join(" with ", lines.Select(line => line.Ingredient))}.", 10, false)]);
        var recipe = await RecipeApiKit.CreateAsync(_mia, save);
        if (published)
        {
            Assert.Equal(HttpStatusCode.OK, (await RecipeApiKit.PublishAsync(_mia, recipe.Id)).StatusCode);
        }

        return recipe;
    }

    private async Task FetchOffersAsync(params OfferProductRow[] rows)
    {
        foreach (var chain in StoreChainList.All)
        {
            // A row that matches no ingredient ("soep" makes it another product), so only jumbo's rows count.
            _source.Answers[(chain.Key, 1)] = FakeOfferSource.Page(FakeOfferSource.Row(chain.Key, "Courgette soep"));
        }

        _source.Answers[("jumbo", 1)] = FakeOfferSource.Page(rows);
        var fetch = _app.Services.GetRequiredService<OffersFetchService>();
        fetch.RequestDelay = TimeSpan.Zero;
        fetch.LogoInterval = TimeSpan.Zero;
        Assert.Empty(await fetch.RunOnceAsync(null, Token));
    }

    private async Task<OffersPageResponse> ReadPageAsync() =>
        (await _mia.GetFromJsonAsync(OfferPaths.Base, RSipeJsonContext.Default.OffersPageResponse, Token))!;

    private async Task<WeekOfferLineResponse> ReadWeekLineAsync(int? groupId = null) =>
        (await _mia.GetFromJsonAsync(OfferPaths.WeekLineOf(groupId), RSipeJsonContext.Default.WeekOfferLineResponse, Token))!;

    private async Task<StorePick> ReadPickAsync() =>
        (await _mia.GetFromJsonAsync(OfferPaths.Stores, RSipeJsonContext.Default.StorePick, Token))!;

    private Task<HttpResponseMessage> PutPickAsync(StoreChains picked) =>
        _mia.PutAsJsonAsync(OfferPaths.Stores, new StorePick(picked), Token);
}

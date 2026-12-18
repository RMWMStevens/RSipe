using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.App.Tests;

// /api/v1/swaps: every member reads, only the admin keeps the list.
public sealed class SwapApiTests : IAsyncLifetime
{
    private const string BoEmail = "bo@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _bo = null!;
    private HttpClient _admin = null!;
    private int _rice;
    private int _pasta;
    private int _quark;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Bo", BoEmail);
        _bo = _app.ClientWithSession(await _app.SignInAsync(BoEmail));
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        _rice = await _app.IngredientIdAsync("rijst");
        _pasta = await _app.IngredientIdAsync("spaghetti");
        _quark = await _app.IngredientIdAsync("kwark");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<CatalogueSwap[]> ListAsync(HttpClient client) =>
        client.GetFromJsonAsync(SwapPaths.Swaps, RSipeJsonContext.Default.CatalogueSwapArray, Token)!;

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, SwapSave save) =>
        client.PostAsync(SwapPaths.Swaps, JsonContent.Create(save, RSipeJsonContext.Default.SwapSave), Token);

    private static Task<HttpResponseMessage> ChangeAsync(HttpClient client, int id, SwapChange change) =>
        client.PutAsync(SwapPaths.Swap(id), JsonContent.Create(change, RSipeJsonContext.Default.SwapChange), Token);

    [Fact]
    public async Task Get_EachSwapCarriesTheShopSectionStapleFlagAndPackOfItsNewIngredient()
    {
        var swaps = await ListAsync(_bo);

        var butter = Assert.Single(swaps, swap => swap.From.NameEn == "butter" && swap.To.NameEn == "plant butter");
        Assert.Equal((SupermarketSection.DairyEggs, false, new PackSize(250, Unit.Gram)), (butter.ToSection, butter.ToIsStaple, butter.ToPack));
        Assert.All(swaps, swap => Assert.NotNull(swap.ToSection));
    }

    [Fact]
    public async Task Get_EveryMemberReadsTheSeededSwaps_ByIngredientAndInOrder()
    {
        var swaps = await ListAsync(_bo);

        Assert.True(swaps.Length > 30);
        var milk = swaps.Where(swap => swap.From.NameEn == "milk").ToList();
        Assert.Equal(["soy drink", "oat drink"], milk.Select(swap => swap.To.NameEn));
        Assert.Equal(swaps.OrderBy(swap => swap.From.Id).Select(swap => swap.From.Id), swaps.Select(swap => swap.From.Id));

        var egg = Assert.Single(swaps, swap => swap.From.NameEn == "egg");
        Assert.Equal((45m, Unit.Millilitre, "aquafaba"), (egg.Factor, egg.Unit, egg.To.NameEn));
        Assert.NotNull(egg.To.Diet);
        Assert.NotNull(egg.To.Allergens);
    }

    [Fact]
    public async Task Get_NotSignedIn_Is401()
    {
        var response = await _app.CreateClient().GetAsync(SwapPaths.Swaps, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Writes_ForAMember_Are403_AndChangeNothing()
    {
        var before = await ListAsync(_admin);
        var first = before[0];

        Assert.Equal(HttpStatusCode.Forbidden, (await AddAsync(_bo, new SwapSave(_rice, _pasta, 1, null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await ChangeAsync(_bo, first.Id, new SwapChange(2, null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _bo.DeleteAsync(SwapPaths.Swap(first.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await _bo.PostAsync(SwapPaths.Move(first.Id, up: false), null, Token)).StatusCode);

        Assert.Equal(before, await ListAsync(_admin));
    }

    [Fact]
    public async Task Add_TheAdminAddsASwapAtTheEnd_WithTrimmedTips()
    {
        var response = await AddAsync(_admin, new SwapSave(_rice, _pasta, 1.5m, Unit.Gram, "  Cook it first.  ", " "));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var added = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.CatalogueSwap, Token))!;
        Assert.Equal(("rijst", "spaghetti", 1.5m, Unit.Gram, "Cook it first.", null), (added.From.NameNl, added.To.NameNl, added.Factor, added.Unit, added.TipNl, added.TipEn));
        Assert.Equal(added, (await ListAsync(_bo)).Single(swap => swap.Id == added.Id));
    }

    [Theory]
    [InlineData(0.001, null, "Factor")]
    [InlineData(100.5, null, "Factor")]
    [InlineData(1, 99, "Unit")]
    public async Task Add_ABrokenRule_Is400_WithItsName(double factor, int? unit, string rule)
    {
        var response = await AddAsync(_admin, new SwapSave(_rice, _pasta, (decimal)factor, unit is null ? null : (Unit)unit, null, null));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains(rule, await response.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
        Assert.Contains(_app.Logs.Lines, line => line.Contains("save rejected, " + rule, StringComparison.Ordinal));
    }

    [Fact]
    public async Task Add_ATipOver200Characters_AnIngredientWithItself_AndAnUnknownIngredient_AreRefused()
    {
        Assert.Equal(HttpStatusCode.BadRequest, (await AddAsync(_admin, new SwapSave(_rice, _pasta, 1, null, new string('a', 201), null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AddAsync(_admin, new SwapSave(_rice, _rice, 1, null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await AddAsync(_admin, new SwapSave(_rice, 99999, 1, null, null, null))).StatusCode);
    }

    [Fact]
    public async Task Add_AnIngredientWithNoCheckedLabels_IsRefused()
    {
        await _app.WithDatabaseAsync(async database =>
        {
            await database.Ingredients.Where(ingredient => ingredient.Id == _pasta).ExecuteUpdateAsync(set => set.SetProperty(ingredient => ingredient.LabelsVerified, false), Token);
            return 0;
        });

        Assert.Equal(HttpStatusCode.BadRequest, (await AddAsync(_admin, new SwapSave(_rice, _pasta, 1, null, null, null))).StatusCode);
    }

    [Fact]
    public async Task Add_APairThatHasASwap_IsRefused()
    {
        Assert.Equal(HttpStatusCode.Created, (await AddAsync(_admin, new SwapSave(_rice, _pasta, 1, null, null, null))).StatusCode);

        var again = await AddAsync(_admin, new SwapSave(_rice, _pasta, 2, null, null, null));

        Assert.Equal(HttpStatusCode.BadRequest, again.StatusCode);
        Assert.Contains("Duplicate", await again.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Add_ABodyThatIsNotASwap_Is400()
    {
        var response = await _admin.PostAsync(SwapPaths.Swaps, new StringContent("[1]", System.Text.Encoding.UTF8, "application/json"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Change_KeepsThePair_AndTakesTheNewFactorUnitAndTips()
    {
        var added = await AddedAsync(_rice, _pasta);

        var response = await ChangeAsync(_admin, added.Id, new SwapChange(2m, Unit.Millilitre, "nl tip", "en tip"));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var changed = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.CatalogueSwap, Token))!;
        Assert.Equal((added.From, added.To, 2m, Unit.Millilitre, "nl tip", "en tip"), (changed.From, changed.To, changed.Factor, changed.Unit, changed.TipNl, changed.TipEn));
        Assert.Equal(HttpStatusCode.BadRequest, (await ChangeAsync(_admin, added.Id, new SwapChange(0, null, null, null))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ChangeAsync(_admin, 99999, new SwapChange(1, null, null, null))).StatusCode);
    }

    [Fact]
    public async Task Move_SwapsPlacesWithTheNeighbour_AndTheFirstCannotGoUp()
    {
        var milk = (await ListAsync(_admin)).Where(swap => swap.From.NameEn == "milk").ToList();
        var third = await AddedAsync(milk[0].From.Id, _pasta);

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.PostAsync(SwapPaths.Move(third.Id, up: true), null, Token)).StatusCode);
        Assert.Equal([milk[0].Id, third.Id, milk[1].Id], await OrderOfAsync("milk"));

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.PostAsync(SwapPaths.Move(milk[0].Id, up: true), null, Token)).StatusCode);
        Assert.Equal([milk[0].Id, third.Id, milk[1].Id], await OrderOfAsync("milk"));

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.PostAsync(SwapPaths.Move(milk[0].Id, up: false), null, Token)).StatusCode);
        Assert.Equal([third.Id, milk[0].Id, milk[1].Id], await OrderOfAsync("milk"));
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.PostAsync(SwapPaths.Move(99999, up: true), null, Token)).StatusCode);
    }

    [Fact]
    public async Task Remove_TakesTheSwapOut_AndClosesTheGapInTheOrder()
    {
        var milk = (await ListAsync(_admin)).Where(swap => swap.From.NameEn == "milk").ToList();

        Assert.Equal(HttpStatusCode.NoContent, (await _admin.DeleteAsync(SwapPaths.Swap(milk[0].Id), Token)).StatusCode);

        Assert.Equal([milk[1].Id], await OrderOfAsync("milk"));
        var positions = await _app.WithDatabaseAsync(database => database.IngredientSwaps.Where(swap => swap.Id == milk[1].Id).Select(swap => swap.Position).ToListAsync(Token));
        Assert.Equal([0], positions);
        Assert.Equal(HttpStatusCode.NotFound, (await _admin.DeleteAsync(SwapPaths.Swap(milk[0].Id), Token)).StatusCode);
    }

    [Fact]
    public async Task Delete_AnIngredientWithASwap_FailsOnTheForeignKey()
    {
        var added = await AddedAsync(_rice, _quark);

        var failed = await Assert.ThrowsAnyAsync<Exception>(() => _app.WithDatabaseAsync(async database =>
        {
            await database.Ingredients.Where(ingredient => ingredient.Id == added.To.Id).ExecuteDeleteAsync(Token);
            return 0;
        }));

        Assert.Contains("FOREIGN KEY", failed.Message, StringComparison.Ordinal);
    }

    private async Task<CatalogueSwap> AddedAsync(int from, int to)
    {
        var response = await AddAsync(_admin, new SwapSave(from, to, 1, null, null, null));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.CatalogueSwap, Token))!;
    }

    private async Task<int[]> OrderOfAsync(string fromEn) =>
        [.. (await ListAsync(_admin)).Where(swap => swap.From.NameEn == fromEn).Select(swap => swap.Id)];
}

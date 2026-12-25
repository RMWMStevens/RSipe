using System.Net.Http.Json;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.AtHome;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;
using static RSipe.App.Tests.Support.WeekKit;

namespace RSipe.App.Tests;

// What a Cooked save takes off the At home list (R20), and GET /api/v1/at-home/cooked. Mia and Robin share the group
// "Home", their default; Cleo is in no group. The test clock stands at 8 December 2026 (WeekKit.Today).
public sealed class CookedAtHomeApiTests : IAsyncLifetime
{
    private static readonly DateOnly Today = WeekKit.Today;

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _robin = null!;
    private HttpClient _cleo = null!;
    private int _miaId;
    private int _robinId;
    private int _cleoId;
    private int _recipe;
    private int _home;
    private AtHomeItem _salmon = null!;
    private AtHomeItem _milk = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", "mia@example.com");
        _robinId = await _app.AddMemberAsync("Robin", "robin@example.com");
        _cleoId = await _app.AddMemberAsync("Cleo", "cleo@example.com");
        _mia = _app.ClientWithSession(await _app.SignInAsync("mia@example.com"));
        _robin = _app.ClientWithSession(await _app.SignInAsync("robin@example.com"));
        _cleo = _app.ClientWithSession(await _app.SignInAsync("cleo@example.com"));
        _home = await CreateGroupAsync(_mia, "Home");
        await GroupKit.JoinAsync(_mia, _robin, _home, _robinId, Token);
        _recipe = await _app.AddPlainRecipeAsync(_miaId, "Salmon curry");
        _salmon = await AddAsync(_mia, new AtHomeAddRequest(await _app.IngredientIdAsync("zalmfilet"), null, 250, Unit.Gram, true, 3));
        _milk = await AddAsync(_mia, new AtHomeAddRequest(await _app.IngredientIdAsync("kokosmelk"), null, null, null, false));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private static async Task<AtHomeItem> AddAsync(HttpClient member, AtHomeAddRequest request)
    {
        var response = await member.PostAsJsonAsync(AtHomePaths.Items, request, RSipeJsonContext.Default.AtHomeAddRequest, Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!;
    }

    private Task<HttpResponseMessage> PutAsync(HttpClient member, int person, params CookedUse[] used) =>
        member.PutAsJsonAsync(RecipePaths.Cooked(_recipe), new CookedSave(Today, [person], used), RSipeJsonContext.Default.CookedSave, Token);

    private async Task<CookedSaved> SaveAsync(HttpClient member, int person, params CookedUse[] used)
    {
        var response = await PutAsync(member, person, used);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.CookedSaved, Token))!;
    }

    private Task<HttpResponseMessage> UndoAsync(HttpClient member, CookedSaved saved) =>
        member.DeleteAsync($"{RecipePaths.Cooked(_recipe)}?rows={string.Join(',', saved.Added)}&taken={saved.Taken}", Token);

    private async Task<CookedAtHome> SheetAsync(HttpClient member) =>
        (await member.GetFromJsonAsync(AtHomePaths.CookedFor(_recipe), RSipeJsonContext.Default.CookedAtHome, Token))!;

    // The list as (id, packs, pack amount, freezer), in its order.
    private async Task<(int?, int, int?, bool)[]> ListAsync(HttpClient member) =>
        [.. (await member.GetFromJsonAsync(AtHomePaths.List, RSipeJsonContext.Default.AtHomeList, Token))!.Items
            .Select(item => (item.Ingredient?.Id, item.Count, item.Pack?.Amount, item.InFreezer))];

    private (int?, int, int?, bool) Salmon(int count) => (_salmon.Ingredient!.Id, count, 250, true);

    private (int?, int, int?, bool) Milk => (_milk.Ingredient!.Id, 1, null, false);

    // What the sheet sends for an item it showed with `had` packs.
    private static CookedUse Use(AtHomeItem item, int had, int take) => new(item.Id, item.Ingredient!.Id, item.Pack, had, take);

    private CookedUse UseSalmon(int had, int take) => Use(_salmon, had, take);

    private CookedUse[] Both => [UseSalmon(3, 2), Use(_milk, 1, 1)];

    [Fact]
    public async Task Save_TakesOffWithTheMark_AndUndoPutsBothBack_Once()
    {
        var saved = await SaveAsync(_mia, _miaId, Both);

        Assert.Single(saved.Added);
        Assert.NotNull(saved.Taken);
        Assert.Equal([Salmon(1)], await ListAsync(_mia));

        Assert.Equal(HttpStatusCode.NoContent, (await UndoAsync(_mia, saved)).StatusCode);
        Assert.Equal([Salmon(3), Milk], await ListAsync(_mia));
        Assert.Empty((await SheetAsync(_mia)).Marked);

        // A second Undo, as after a lost answer, puts nothing back twice.
        Assert.Equal(HttpStatusCode.NoContent, (await UndoAsync(_mia, saved)).StatusCode);
        Assert.Equal([Salmon(3), Milk], await ListAsync(_mia));
    }

    [Fact]
    public async Task Sheet_OfAnotherMember_ShowsTheMarkedDay_AndTheDefaultGroupsList()
    {
        var before = await SheetAsync(_robin);
        Assert.Empty(before.Marked);
        Assert.Equal([_salmon.Id, _milk.Id], before.Items.Select(item => item.Id));

        await SaveAsync(_mia, _miaId);

        Assert.Equal([Today], (await SheetAsync(_robin)).Marked);
        // Cleo shares no list with Mia: her own, empty, and Mia's mark is not hers.
        var cleo = await SheetAsync(_cleo);
        Assert.Empty(cleo.Items);
        Assert.Empty(cleo.Marked);
    }

    [Fact]
    public async Task Save_WithACountThatIsNotTheRowsAnyMore_SavesNeitherTheMarkNorTheList()
    {
        // Mia cooks and takes 2 packs; Robin's sheet still shows 3.
        await SaveAsync(_mia, _miaId, UseSalmon(3, 2));

        var response = await PutAsync(_robin, _robinId, Use(_milk, 1, 1), UseSalmon(3, 2));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal([Salmon(1), Milk], await ListAsync(_mia));
        await using var database = _app.NewContext();
        Assert.Equal([_miaId], database.CookedMeals.Select(row => row.UserId));
    }

    [Fact]
    public async Task Save_WithSomeoneElsesItem_IsRefused()
    {
        var response = await PutAsync(_cleo, _cleoId, UseSalmon(3, 3));

        // Cleo may not see Mia's recipe or list; with a recipe of her own the item is still not on her list.
        var own = await _app.AddPlainRecipeAsync(_cleoId, "Cleo soup");
        var other = await _cleo.PutAsJsonAsync(RecipePaths.Cooked(own), new CookedSave(Today, [_cleoId], [UseSalmon(3, 3)]),
            RSipeJsonContext.Default.CookedSave, Token);

        Assert.NotEqual(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(HttpStatusCode.Conflict, other.StatusCode);
        Assert.Equal([Salmon(3), Milk], await ListAsync(_mia));
    }

    [Fact]
    public async Task Save_AfterTheRowsPackChanged_IsRefused()
    {
        var response = await _robin.PutAsJsonAsync(AtHomePaths.Item(_salmon.Id), new AtHomeUpdateRequest(500, Unit.Gram, true),
            RSipeJsonContext.Default.AtHomeUpdateRequest, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);

        var save = await PutAsync(_mia, _miaId, UseSalmon(3, 1));

        Assert.Equal(HttpStatusCode.Conflict, save.StatusCode);
        Assert.Empty((await SheetAsync(_mia)).Marked);
    }

    [Fact]
    public async Task Undo_AfterLeavingTheGroup_RemovesTheMark_AndAnswers404()
    {
        var saved = await SaveAsync(_robin, _robinId, UseSalmon(3, 3));
        Assert.Equal(HttpStatusCode.NoContent, (await _robin.DeleteAsync(GroupPaths.Mine(_home), Token)).StatusCode);

        var response = await UndoAsync(_robin, saved);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([Milk], await ListAsync(_mia));
        Assert.Empty((await SheetAsync(_mia)).Marked);
    }

    [Fact]
    public async Task Undo_AfterTheIngredientWasRemoved_PutsBackTheRest_AndAnswers404()
    {
        var lovage = await _app.AddIngredientAsync("lavas", "lovage", pluralEn: "lovages", verified: true);
        var item = await AddAsync(_mia, new AtHomeAddRequest(lovage, null, 100, Unit.Gram, false));
        var saved = await SaveAsync(_mia, _miaId, UseSalmon(3, 1), Use(item, 1, 1));
        var admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        Assert.Equal(HttpStatusCode.NoContent, (await admin.RemoveAsync(lovage)).StatusCode);

        var response = await UndoAsync(_mia, saved);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([Salmon(3), Milk], await ListAsync(_mia));
        Assert.Empty((await SheetAsync(_mia)).Marked);
    }

    [Theory]
    [InlineData(3, 0)]
    [InlineData(3, 4)]
    public async Task Save_TakingNoPackOrMoreThanShown_Is400_AndSavesNothing(int had, int take)
    {
        var response = await PutAsync(_mia, _miaId, UseSalmon(had, take));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([Salmon(3), Milk], await ListAsync(_mia));
        Assert.Empty((await SheetAsync(_mia)).Marked);
    }

    [Fact]
    public async Task Save_OnADayAlreadyMarked_StillTakesWhatWasPicked_AndUndoPutsItBack()
    {
        await SaveAsync(_mia, _miaId);

        var again = await SaveAsync(_mia, _miaId, UseSalmon(3, 1));

        Assert.Empty(again.Added);
        Assert.Equal([Salmon(2), Milk], await ListAsync(_mia));
        Assert.Equal(HttpStatusCode.NoContent, (await UndoAsync(_mia, again)).StatusCode);
        Assert.Equal([Salmon(3), Milk], await ListAsync(_mia));
        // The first save's mark stays.
        Assert.Equal([Today], (await SheetAsync(_mia)).Marked);
    }

    [Fact]
    public async Task Undo_AfterTheHoldRanOut_RemovesTheMark_AndAnswers404()
    {
        var saved = await SaveAsync(_mia, _miaId, UseSalmon(3, 3));
        _app.Clock.Advance(TimeSpan.FromMinutes(11));

        var response = await UndoAsync(_mia, saved);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal([Milk], await ListAsync(_mia));
        Assert.Empty((await SheetAsync(_mia)).Marked);
    }

    [Fact]
    public async Task Sheet_OfARecipeTheCallerMayNotSee_Is404()
    {
        var draft = await _app.AddPlainRecipeAsync(_miaId, "Mia draft", published: false);

        var response = await _cleo.GetAsync(AtHomePaths.CookedFor(draft), Token);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}

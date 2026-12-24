using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.AtHome;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using static RSipe.App.Tests.Support.WeekKit;

namespace RSipe.App.Tests;

/// <summary>
/// The At home API: whose list a member gets (R2), the limits of an item (R4, R24), the merge of a second add (R5),
/// the step that two members can make at once (R6), the change of pack and tick (R7) and the ready-to-eat items (R24, R25).
/// </summary>
public sealed class AtHomeApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";
    private const string Cleo = "cleo@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private HttpClient _cleo = null!;
    private int _basId;
    private int _group;
    private int _salmon;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
        _basId = await _app.AddMemberAsync("Bas", Bas);
        await _app.AddMemberAsync("Cleo", Cleo);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _bas = _app.ClientWithSession(await _app.SignInAsync(Bas));
        _cleo = _app.ClientWithSession(await _app.SignInAsync(Cleo));
        _group = await CreateGroupAsync(_mia, "Home");
        await GroupKit.JoinAsync(_mia, _bas, _group, _basId, Token);
        _salmon = await _app.IngredientIdAsync("zalmfilet");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<HttpResponseMessage> AddAsync(HttpClient client, int? group, AtHomeAddRequest request) =>
        client.PostAsJsonAsync(AtHomePaths.Of(AtHomePaths.Items, group), request, RSipeJsonContext.Default.AtHomeAddRequest, Token);

    private Task<HttpResponseMessage> StepAsync(HttpClient client, int? group, int id, int delta) =>
        client.PostAsJsonAsync(AtHomePaths.Of(AtHomePaths.Step(id), group), new AtHomeStepRequest(delta), RSipeJsonContext.Default.AtHomeStepRequest, Token);

    private Task<HttpResponseMessage> UpdateAsync(HttpClient client, int? group, int id, AtHomeUpdateRequest request) =>
        client.PutAsJsonAsync(AtHomePaths.Of(AtHomePaths.Item(id), group), request, RSipeJsonContext.Default.AtHomeUpdateRequest, Token);

    private async Task<AtHomeList> ListAsync(HttpClient client, int? group = null) =>
        (await client.GetFromJsonAsync(AtHomePaths.Of(AtHomePaths.List, group), RSipeJsonContext.Default.AtHomeList, Token))!;

    private async Task<AtHomeItem> AddIngredientAsync(HttpClient client, int? group, int? packAmount = 250, Unit? packUnit = Unit.Gram, bool inFreezer = true)
    {
        var response = await AddAsync(client, group, new AtHomeAddRequest(_salmon, null, packAmount, packUnit, inFreezer));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!;
    }

    private Task SeedRowsAsync(int count, bool readyToo = false) =>
        _app.WithDatabaseAsync(async database =>
        {
            var now = new DateTime(2026, 12, 8, 12, 0, 0, DateTimeKind.Utc);
            for (var index = 0; index < count; index++)
            {
                database.AtHomeItems.Add(new AtHomeRow { GroupId = _group, IngredientId = _salmon, Count = 1, PackAmount = 100 + index, PackUnit = Unit.Gram, CreatedAt = now });
            }

            if (readyToo)
            {
                database.AtHomeItems.Add(new AtHomeRow { GroupId = _group, Name = "Frozen pizza", Count = 1, CreatedAt = now });
            }

            await database.SaveChangesAsync(Token);
            return 0;
        });

    // R2: the list is the default group's, and anyone else gets 404.
    [Fact]
    public async Task List_WithoutAGroup_UsesTheDefaultGroupsList()
    {
        await AddIngredientAsync(_mia, null);

        var mias = await ListAsync(_mia);
        Assert.Equal(_group, mias.GroupId);
        Assert.Equal("Home", mias.GroupName);
        Assert.Single(mias.Items);

        // Bas accepted the same group, so his default is it too.
        Assert.Single((await ListAsync(_bas)).Items);

        // Cleo has no group: her own list, which is empty.
        var cleos = await ListAsync(_cleo);
        Assert.Null(cleos.GroupId);
        Assert.Null(cleos.GroupName);
        Assert.Empty(cleos.Items);
    }

    [Fact]
    public async Task List_AnInvitedPerson_GetsNotFoundUntilTheyAccept()
    {
        await AddIngredientAsync(_mia, _group);
        var danId = await _app.AddMemberAsync("Dan", "dan@example.com");
        await GroupKit.InviteAsync(_mia, _group, danId, Token);
        var dan = _app.ClientWithSession(await _app.SignInAsync("dan@example.com"));

        Assert.Equal(HttpStatusCode.NotFound, (await dan.GetAsync(AtHomePaths.Of(AtHomePaths.List, _group), Token)).StatusCode);

        await GroupKit.AcceptAsync(dan, _group, Token);

        Assert.Single((await ListAsync(dan, _group)).Items);
    }

    [Fact]
    public async Task List_AMemberOfAnotherGroup_GetsNotFound()
    {
        await AddIngredientAsync(_mia, _group);
        var other = await CreateGroupAsync(_cleo, "Other");

        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.GetAsync(AtHomePaths.Of(AtHomePaths.List, _group), Token)).StatusCode);
        Assert.Empty((await ListAsync(_cleo, other)).Items);
    }

    [Fact]
    public async Task List_AFormerMember_GetsNotFound()
    {
        await AddIngredientAsync(_mia, _group);
        Assert.Equal(HttpStatusCode.NoContent, (await _bas.DeleteAsync(GroupPaths.Mine(_group), Token)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _bas.GetAsync(AtHomePaths.Of(AtHomePaths.List, _group), Token)).StatusCode);
        // Without the group Bas has his own list again.
        Assert.Empty((await ListAsync(_bas)).Items);
    }

    [Fact]
    public async Task Mutations_AnOutsidersItem_GetsNotFound()
    {
        var item = await AddIngredientAsync(_mia, _group);

        Assert.Equal(HttpStatusCode.NotFound, (await StepAsync(_cleo, _group, item.Id, 1)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await UpdateAsync(_cleo, _group, item.Id, new AtHomeUpdateRequest(500, Unit.Gram, false))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.DeleteAsync(AtHomePaths.Of(AtHomePaths.Item(item.Id), _group), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await StepAsync(_cleo, null, item.Id, 1)).StatusCode);
        Assert.Equal(1, Assert.Single((await ListAsync(_mia, _group)).Items).Count);
    }

    // R5: the same ingredient with the same pack and tick raises the count; another size or tick is a row of its own.
    [Fact]
    public async Task Add_SameIngredientSamePackAndTick_RaisesTheCount()
    {
        var first = await AddIngredientAsync(_mia, _group);

        var merged = await AddAsync(_mia, _group, new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, true));
        Assert.Equal(HttpStatusCode.OK, merged.StatusCode);
        Assert.Equal(2, (await merged.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!.Count);

        Assert.Equal(HttpStatusCode.Created, (await AddAsync(_mia, _group, new AtHomeAddRequest(_salmon, null, 500, Unit.Gram, true))).StatusCode);
        Assert.Equal(HttpStatusCode.Created, (await AddAsync(_mia, _group, new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, false))).StatusCode);

        var items = (await ListAsync(_mia, _group)).Items;
        Assert.Equal(3, items.Length);
        Assert.Equal(2, items.Single(item => item.Id == first.Id).Count);
    }

    [Fact]
    public async Task Add_WithoutAnAmount_TheSameIngredientRaisesTheCount()
    {
        await AddIngredientAsync(_mia, _group, packAmount: null, packUnit: null);

        var merged = await AddAsync(_mia, _group, new AtHomeAddRequest(_salmon, null, null, null, true));

        Assert.Equal(HttpStatusCode.OK, merged.StatusCode);
        Assert.Equal(2, (await merged.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!.Count);
        Assert.Single((await ListAsync(_mia, _group)).Items);
    }

    [Fact]
    public async Task Add_AtTheCountMax_IsRejected()
    {
        var item = await AddIngredientAsync(_mia, _group);
        await _app.WithDatabaseAsync(async database =>
        {
            await database.AtHomeItems.Where(row => row.Id == item.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.Count, 99), Token);
            return 0;
        });

        var response = await AddAsync(_mia, _group, new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, true));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ValidationProblemBody, Token);
        Assert.Contains("TooMany", problem!.Errors!["count"]);
    }

    [Fact]
    public async Task Add_WithACount_AddsThatManyPacks()
    {
        var response = await AddAsync(_mia, _group, new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, true, 3));
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(3, (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!.Count);

        var merged = await AddAsync(_mia, _group, new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, true, 2));
        Assert.Equal(HttpStatusCode.OK, merged.StatusCode);
        Assert.Equal(5, (await merged.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!.Count);
        Assert.Single((await ListAsync(_mia, _group)).Items);
    }

    [Fact]
    public async Task Add_WithACountThatWouldPassTheMax_IsRejected()
    {
        var item = await AddIngredientAsync(_mia, _group);
        await _app.WithDatabaseAsync(async database =>
        {
            await database.AtHomeItems.Where(row => row.Id == item.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.Count, 98), Token);
            return 0;
        });

        var response = await AddAsync(_mia, _group, new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, true, 3));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ValidationProblemBody, Token);
        Assert.Contains("TooMany", problem!.Errors!["count"]);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(100)]
    public async Task Add_WithACountOutsideTheLimits_IsRejected(int count)
    {
        var response = await AddAsync(_mia, _group, new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, true, count));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Add_AReadyItemWithACount_AddsThatMany()
    {
        var response = await AddAsync(_mia, _group, new AtHomeAddRequest(null, "Frozen pizza", null, null, false, 2));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(2, (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!.Count);
    }

    [Fact]
    public async Task Add_ToAFullList_IsConflict()
    {
        await SeedRowsAsync(99, readyToo: true);

        var response = await AddAsync(_mia, _group, new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, true));

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(100, (await ListAsync(_mia, _group)).Items.Length);
    }

    [Fact]
    public async Task Add_AnUnknownIngredient_IsRejected()
    {
        var response = await AddAsync(_mia, _group, new AtHomeAddRequest(999999, null, null, null, false));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // An ingredient typed in someone else's draft is hidden: the answer would hold its names.
    [Fact]
    public async Task Add_AnIngredientHiddenFromTheCaller_IsRejected_ButAHeldOneCanBeAddedAgain()
    {
        var hidden = await _app.WithDatabaseAsync(async database =>
        {
            var ingredient = new Ingredient { NameNl = "geheim", NameNlNormalized = "geheim" };
            var draft = new Recipe { AuthorId = _basId, Name = "Draft", NameNormalized = "draft", YieldAmount = 2, Version = 1, CreatedAt = DateTime.UtcNow, UpdatedAt = DateTime.UtcNow };
            draft.Ingredients.Add(new RecipeIngredient { Ingredient = ingredient, Position = 0 });
            database.Recipes.Add(draft);
            await database.SaveChangesAsync(Token);
            return ingredient.Id;
        });
        var request = new AtHomeAddRequest(hidden, null, null, null, false);

        var refused = await AddAsync(_mia, _group, request);
        var byTheAuthor = await AddAsync(_bas, _group, request);
        var onTheList = await AddAsync(_mia, _group, request);

        Assert.Equal(HttpStatusCode.BadRequest, refused.StatusCode);
        Assert.Equal(HttpStatusCode.Created, byTheAuthor.StatusCode);
        Assert.Equal(HttpStatusCode.OK, onTheList.StatusCode);

        // Mia's cross takes the row that showed it to her: her Undo still puts it back.
        var item = (await onTheList.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!;
        var removed = await _mia.DeleteAsync(AtHomePaths.Of(AtHomePaths.Item(item.Id), _group), Token);
        var undone = await AddAsync(_mia, _group, request);

        Assert.Equal(HttpStatusCode.NoContent, removed.StatusCode);
        Assert.Equal(HttpStatusCode.Created, undone.StatusCode);

        // The same after a step takes off the last pack.
        var again = (await undone.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!;
        await StepAsync(_mia, _group, again.Id, -1);

        Assert.Equal(HttpStatusCode.Created, (await AddAsync(_mia, _group, request)).StatusCode);
    }

    // The admin's replace can add counts past the maximum: such a row can still go down.
    [Fact]
    public async Task Step_ARowAboveTheCountMax_GoesDownAndNotUp()
    {
        var item = await AddIngredientAsync(_mia, _group);
        await _app.WithDatabaseAsync(async database =>
        {
            await database.AtHomeItems.Where(row => row.Id == item.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.Count, 120), Token);
            return 0;
        });

        var up = await StepAsync(_mia, _group, item.Id, 1);
        var down = await StepAsync(_mia, _group, item.Id, -1);

        Assert.Equal(HttpStatusCode.BadRequest, up.StatusCode);
        Assert.Equal(HttpStatusCode.OK, down.StatusCode);
        Assert.Equal(119, (await down.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!.Count);
    }

    [Fact]
    public async Task Add_ABadPackUnit_IsRejected()
    {
        var response = await AddAsync(_mia, _group, new AtHomeAddRequest(_salmon, null, 250, Unit.Tablespoon, false));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    // R6: the step, not the new total.
    [Fact]
    public async Task Step_OnePackMoreAndLess_ChangesTheCount_AndTheLastPackRemovesTheRow()
    {
        var item = await AddIngredientAsync(_mia, _group);

        var more = await StepAsync(_mia, _group, item.Id, 1);
        Assert.Equal(HttpStatusCode.OK, more.StatusCode);
        Assert.Equal(2, (await more.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!.Count);

        Assert.Equal(HttpStatusCode.OK, (await StepAsync(_mia, _group, item.Id, -1)).StatusCode);
        var last = await StepAsync(_mia, _group, item.Id, -1);
        Assert.Equal(HttpStatusCode.NoContent, last.StatusCode);
        Assert.Empty((await ListAsync(_mia, _group)).Items);
    }

    [Fact]
    public async Task Step_TwoMembersAtOnce_BothCount()
    {
        var item = await AddIngredientAsync(_mia, _group);

        var steps = await Task.WhenAll(StepAsync(_mia, _group, item.Id, 1), StepAsync(_bas, _group, item.Id, 1));

        Assert.All(steps, step => Assert.Equal(HttpStatusCode.OK, step.StatusCode));
        Assert.Equal(3, Assert.Single((await ListAsync(_mia, _group)).Items).Count);
    }

    [Fact]
    public async Task Add_TwoMembersAtOnce_BothCount()
    {
        await AddIngredientAsync(_mia, _group);

        var adds = await Task.WhenAll(
            AddAsync(_mia, _group, new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, true)),
            AddAsync(_bas, _group, new AtHomeAddRequest(_salmon, null, 250, Unit.Gram, true)));

        Assert.All(adds, add => Assert.Equal(HttpStatusCode.OK, add.StatusCode));
        Assert.Equal(3, Assert.Single((await ListAsync(_mia, _group)).Items).Count);
    }

    [Fact]
    public async Task Step_AtTheCountMax_IsRejected()
    {
        var item = await AddIngredientAsync(_mia, _group);
        await _app.WithDatabaseAsync(async database =>
        {
            await database.AtHomeItems.Where(row => row.Id == item.Id).ExecuteUpdateAsync(set => set.SetProperty(row => row.Count, 99), Token);
            return 0;
        });

        var response = await StepAsync(_mia, _group, item.Id, 1);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        var problem = await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ValidationProblemBody, Token);
        Assert.Contains("TooMany", problem!.Errors!["count"]);
    }

    [Fact]
    public async Task Step_WithAnotherDelta_IsRejected()
    {
        var item = await AddIngredientAsync(_mia, _group);

        Assert.Equal(HttpStatusCode.BadRequest, (await StepAsync(_mia, _group, item.Id, 2)).StatusCode);
    }

    // R7: the pack size and the freezer tick change in the sheet.
    [Fact]
    public async Task Update_ChangesThePackAndTheTick()
    {
        var item = await AddIngredientAsync(_mia, _group);

        var response = await UpdateAsync(_mia, _group, item.Id, new AtHomeUpdateRequest(500, Unit.Gram, false));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!;
        Assert.Equal(new PackSize(500, Unit.Gram), updated.Pack);
        Assert.False(updated.InFreezer);
    }

    [Fact]
    public async Task Update_MakingTwoRowsEqual_MergesThem()
    {
        var first = await AddIngredientAsync(_mia, _group, 250);
        var second = await AddIngredientAsync(_mia, _group, 500);

        var response = await UpdateAsync(_mia, _group, second.Id, new AtHomeUpdateRequest(250, Unit.Gram, true));

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var merged = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!;
        Assert.Equal(first.Id, merged.Id);
        Assert.Equal(2, merged.Count);
        Assert.Single((await ListAsync(_mia, _group)).Items);
    }

    // R24: a typed name becomes a ready-to-eat item, with its own limits.
    [Theory]
    [InlineData("")]
    [InlineData("xxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxxx")]
    [InlineData("two\nlines")]
    [InlineData("see https://example.com")]
    public async Task Add_ReadyName_BreakingTheNameRule_IsRejected(string name)
    {
        var response = await AddAsync(_mia, _group, new AtHomeAddRequest(null, name, null, null, false));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Add_ReadyName_HasNoPackAndNoTick()
    {
        var response = await AddAsync(_mia, _group, new AtHomeAddRequest(null, "Frozen pizza", null, null, false));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var item = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!;
        Assert.Null(item.Ingredient);
        Assert.Equal("Frozen pizza", item.Name);
        Assert.Null(item.Pack);
        Assert.False(item.InFreezer);
        Assert.Equal(1, item.Count);
    }

    [Fact]
    public async Task Add_ReadyName_TheSameNameCapitalsAside_RaisesTheCount()
    {
        Assert.Equal(HttpStatusCode.Created, (await AddAsync(_mia, _group, new AtHomeAddRequest(null, "Pizza", null, null, false))).StatusCode);

        var merged = await AddAsync(_mia, _group, new AtHomeAddRequest(null, "pizza", null, null, false));

        Assert.Equal(HttpStatusCode.OK, merged.StatusCode);
        Assert.Equal(2, (await merged.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!.Count);
        Assert.Single((await ListAsync(_mia, _group)).Items);
    }

    [Fact]
    public async Task Update_AReadyItem_IsRejected()
    {
        var response = await AddAsync(_mia, _group, new AtHomeAddRequest(null, "Frozen pizza", null, null, false));
        var item = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!;

        Assert.Equal(HttpStatusCode.BadRequest, (await UpdateAsync(_mia, _group, item.Id, new AtHomeUpdateRequest(250, Unit.Gram, true))).StatusCode);
    }

    [Fact]
    public async Task Step_AndDelete_WorkForAReadyItem()
    {
        var response = await AddAsync(_mia, _group, new AtHomeAddRequest(null, "Frozen pizza", null, null, false));
        var item = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AtHomeItem, Token))!;

        Assert.Equal(HttpStatusCode.OK, (await StepAsync(_mia, _group, item.Id, 1)).StatusCode);
        Assert.Equal(2, Assert.Single((await ListAsync(_mia, _group)).Items).Count);
        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(AtHomePaths.Of(AtHomePaths.Item(item.Id), _group), Token)).StatusCode);
        Assert.Empty((await ListAsync(_mia, _group)).Items);
    }

    [Fact]
    public async Task Delete_AnItemThatIsGone_GetsNotFound()
    {
        var item = await AddIngredientAsync(_mia, _group);
        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(AtHomePaths.Of(AtHomePaths.Item(item.Id), _group), Token)).StatusCode);

        Assert.Equal(HttpStatusCode.NotFound, (await _mia.DeleteAsync(AtHomePaths.Of(AtHomePaths.Item(item.Id), _group), Token)).StatusCode);
    }
}

using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;

namespace RSipe.App.Tests;

// Cooked marks: GET/PUT/DELETE /api/v1/recipes/{id}/cooked, the week plan's tick, the list's last day eaten and the
// "Remember what I ate" switch. Dirk wrote the recipe. Mia and Robin are in the group "Home", Cleo is invited to it,
// and Dirk is in no group. The test clock stands at 8 December 2026 (WeekKit.Today).
public sealed class CookedApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Robin = "robin@example.com";
    private const string Cleo = "cleo@example.com";
    private const string Dirk = "dirk@example.com";

    private static readonly DateOnly Today = WeekKit.Today;

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _robin = null!;
    private HttpClient _cleo = null!;
    private HttpClient _dirk = null!;
    private int _miaId;
    private int _robinId;
    private int _cleoId;
    private int _dirkId;
    private int _home;
    private int _recipe;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _robinId = await _app.AddMemberAsync("Robin", Robin);
        _cleoId = await _app.AddMemberAsync("Cleo", Cleo);
        _dirkId = await _app.AddMemberAsync("Dirk", Dirk);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _robin = _app.ClientWithSession(await _app.SignInAsync(Robin));
        _cleo = _app.ClientWithSession(await _app.SignInAsync(Cleo));
        _dirk = _app.ClientWithSession(await _app.SignInAsync(Dirk));
        _recipe = await _app.AddPlainRecipeAsync(_dirkId, "Dirk soup");

        _home = (await (await _mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Home"), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;
        await GroupKit.JoinAsync(_mia, _robin, _home, _robinId, Token);
        Assert.Equal(HttpStatusCode.OK, (await GroupKit.InviteAsync(_mia, _home, _cleoId, Token)).StatusCode);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<HttpResponseMessage> PutAsync(HttpClient client, CookedSave save, int? recipe = null) =>
        client.PutAsJsonAsync(RecipePaths.Cooked(recipe ?? _recipe), save, RSipeJsonContext.Default.CookedSave, Token);

    private async Task<CookedSaved> SaveAsync(HttpClient client, DateOnly day, int[] people, int? recipe = null)
    {
        var response = await PutAsync(client, new CookedSave(day, people), recipe);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.CookedSaved, Token))!;
    }

    private async Task<CookedPerson[]> PeopleAsync(HttpClient client, string eating, int? recipe = null)
    {
        var response = await client.GetAsync(RecipePaths.Cooked(recipe ?? _recipe) + "?eating=" + eating, Token);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.CookedPersonArray, Token))!;
    }

    private Task<HttpResponseMessage> UndoAsync(HttpClient client, params int[] rows) =>
        client.DeleteAsync(RecipePaths.Cooked(_recipe) + "?rows=" + string.Join(',', rows), Token);

    private Task<List<(int UserId, DateOnly Day)>> StoredAsync(int? recipe = null) =>
        _app.WithDatabaseAsync(database => database.CookedMeals
            .Where(row => recipe == null || row.RecipeId == recipe)
            .OrderBy(row => row.Id)
            .Select(row => new ValueTuple<int, DateOnly>(row.UserId, row.Day))
            .ToListAsync(Token));

    private Task<HttpResponseMessage> SetRememberAsync(HttpClient client, bool? remember) =>
        client.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [], [], null, remember));

    [Fact]
    public async Task Save_ADayInTheFutureBeyondTheRoom_IsRefused()
    {
        var response = await PutAsync(_mia, new CookedSave(Today.AddDays(2), [_miaId]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Save_ADayTooFarBackBeyondTheRoom_IsRefused()
    {
        var response = await PutAsync(_mia, new CookedSave(Today.AddDays(-8), [_miaId]));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    // One day of room at each end, for a device whose today differs from the server's UTC today.
    [Fact]
    public async Task Save_TheRoomDaysAtBothEnds_AreAccepted()
    {
        Assert.Single((await SaveAsync(_mia, Today.AddDays(1), [_miaId])).Added);
        Assert.Single((await SaveAsync(_mia, Today.AddDays(-7), [_miaId])).Added);
        Assert.Equal(2, (await StoredAsync()).Count);
    }

    [Fact]
    public async Task Save_AStranger_IsRefusedAsAnUnknownId_AndNothingIsSaved()
    {
        var response = await PutAsync(_mia, new CookedSave(Today, [_miaId, _dirkId]));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Save_AnInvitedPerson_IsRefusedAsAnUnknownId()
    {
        var response = await PutAsync(_mia, new CookedSave(Today, [_cleoId]));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Save_APersonWhoseSwitchIsOff_IsRefused_AndNothingIsSaved()
    {
        await SetRememberAsync(_robin, false);

        var response = await PutAsync(_mia, new CookedSave(Today, [_miaId, _robinId]));

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Save_NobodyTicked_IsRefused()
    {
        var response = await PutAsync(_mia, new CookedSave(Today, []));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Save_ABodyWithoutPeople_IsRefused()
    {
        // The JSON reader does not enforce the non-nullable People: a body without it answers 400, not a 500.
        var content = new StringContent($"{{\"day\":\"{Today:yyyy-MM-dd}\"}}", System.Text.Encoding.UTF8, "application/json");
        var response = await _mia.PutAsync(RecipePaths.Cooked(_recipe), content, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Save_OneRowPerPersonRecipeAndDay_TheSameAgainAddsNothing()
    {
        var first = await SaveAsync(_mia, Today, [_miaId, _robinId]);
        Assert.Equal(2, first.Added.Count);

        var again = await SaveAsync(_mia, Today, [_miaId, _robinId]);
        Assert.Empty(again.Added);
        Assert.Equal(2, (await StoredAsync()).Count);

        // Another day is another row.
        Assert.Equal(2, (await SaveAsync(_mia, Today.AddDays(-1), [_miaId, _robinId])).Added.Count);
        Assert.Equal(4, (await StoredAsync()).Count);
    }

    [Fact]
    public async Task Save_UndoRemovesOnlyTheRowsThisSaveAdded()
    {
        var first = await SaveAsync(_mia, Today, [_miaId]);
        var second = await SaveAsync(_robin, Today, [_miaId, _robinId]);
        // Robin's save adds only Robin's row: Mia's row was already there.
        Assert.DoesNotContain(first.Added[0], second.Added);
        var robinRow = Assert.Single(second.Added);

        Assert.Equal(HttpStatusCode.NoContent, (await UndoAsync(_mia, robinRow)).StatusCode);

        var stored = await StoredAsync();
        Assert.Single(stored);
        Assert.Equal((_miaId, Today), stored[0]);
    }

    [Fact]
    public async Task Undo_AStrangersRowId_AndARowOfAnotherRecipe_Stay()
    {
        var mine = await SaveAsync(_mia, Today, [_miaId]);
        var other = await _app.AddPlainRecipeAsync(_dirkId, "Other soup");
        var otherSave = await SaveAsync(_mia, Today, [_miaId], other);

        // Dirk, in no group, sends Mia's row id: the row stays, and the answer is the same 204.
        Assert.Equal(HttpStatusCode.NoContent, (await UndoAsync(_dirk, mine.Added[0])).StatusCode);
        // A row id of another recipe stays too, whoever sends it.
        Assert.Equal(HttpStatusCode.NoContent, (await UndoAsync(_mia, otherSave.Added[0])).StatusCode);

        Assert.Equal(2, (await StoredAsync()).Count);
    }

    [Fact]
    public async Task Undo_WithoutRows_OrWithABadRow_Answers400()
    {
        var saved = await SaveAsync(_mia, Today, [_miaId]);

        // No rows at all, a part that is not a number, and a part that is not positive: all 400, and the row stays.
        Assert.Equal(HttpStatusCode.BadRequest, (await _mia.DeleteAsync(RecipePaths.Cooked(_recipe), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _mia.DeleteAsync(RecipePaths.Cooked(_recipe) + "?rows=abc", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _mia.DeleteAsync(RecipePaths.Cooked(_recipe) + "?rows=-1", Token)).StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, (await _mia.DeleteAsync(RecipePaths.Cooked(_recipe) + "?rows=" + saved.Added[0] + ",abc", Token)).StatusCode);

        Assert.Single(await StoredAsync());
    }

    [Fact]
    public async Task Save_OwnDraft_CanBeMarked_AndAnotherMembersDraft_Cannot()
    {
        var draft = await _app.AddPlainRecipeAsync(_miaId, "Mia draft", published: false);

        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_mia, new CookedSave(Today, [_miaId]), draft)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(_robin, new CookedSave(Today, [_robinId]), draft)).StatusCode);
    }

    [Fact]
    public async Task Save_WithTheRecipeDeleted_TheRowsGoWithIt()
    {
        await SaveAsync(_mia, Today, [_miaId]);

        Assert.Equal(HttpStatusCode.NoContent, (await _dirk.DeleteAsync(RecipePaths.Recipe(_recipe), Token)).StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task People_ListsThePick_WithTheSwitchOfEach()
    {
        var group = await PeopleAsync(_mia, "g" + _home);
        Assert.Equal([_miaId, _robinId], group.Select(person => person.Id).Order().ToArray());
        Assert.All(group, person => Assert.True(person.Keeps));

        Assert.Equal([_miaId], (await PeopleAsync(_mia, "me")).Select(person => person.Id).ToArray());
        Assert.Equal([_miaId, _robinId], (await PeopleAsync(_mia, "u" + _robinId)).Select(person => person.Id).Order().ToArray());

        // Off: the person is still named, with Keeps false, so the sheet can say they do not keep what they ate.
        await SetRememberAsync(_robin, false);
        var robin = (await PeopleAsync(_mia, "g" + _home)).Single(person => person.Id == _robinId);
        Assert.False(robin.Keeps);

        // A pick the caller may not make answers as an unknown id.
        Assert.Equal(HttpStatusCode.NotFound, (await _dirk.GetAsync(RecipePaths.Cooked(_recipe) + "?eating=g" + _home, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _mia.GetAsync(RecipePaths.Cooked(_recipe) + "?eating=u" + _dirkId, Token)).StatusCode);
    }

    [Fact]
    public async Task People_AnUnknownRecipe_IsNotFound()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _mia.GetAsync(RecipePaths.Cooked(_recipe + 100) + "?eating=me", Token)).StatusCode);
    }

    [Fact]
    public async Task SwitchOff_DeletesTheMembersRowsAtOnce_AndANullSaveKeepsTheChoice()
    {
        await SaveAsync(_mia, Today, [_miaId, _robinId]);
        await SaveAsync(_robin, Today.AddDays(-1), [_robinId]);

        Assert.Equal(HttpStatusCode.OK, (await SetRememberAsync(_robin, false)).StatusCode);
        Assert.Equal([(_miaId, Today)], await StoredAsync());
        Assert.False((await _robin.GetRulesAsync()).RememberWhatIAte);

        // An older client that sends no value keeps the stored choice off.
        Assert.Equal(HttpStatusCode.OK, (await SetRememberAsync(_robin, null)).StatusCode);
        Assert.False((await _robin.GetRulesAsync()).RememberWhatIAte);

        // Back on: marking works again.
        Assert.Equal(HttpStatusCode.OK, (await SetRememberAsync(_robin, true)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_mia, new CookedSave(Today, [_robinId]))).StatusCode);
    }

    [Fact]
    public async Task WeekTick_ShowsWhenSomeoneOfThePlanMarkedTheRecipeOnItsCookingDay()
    {
        var meal = await WeekKit.AddAsync(_mia, WeekKit.Request(_home, _recipe, Today));
        Assert.False((await WeekKit.ListAsync(_mia, _home)).Single(row => row.Id == meal.Id).MarkedCooked);

        // Marked on another day than the cooking day: no tick.
        await SaveAsync(_mia, Today.AddDays(-1), [_miaId]);
        Assert.False((await WeekKit.ListAsync(_mia, _home)).Single(row => row.Id == meal.Id).MarkedCooked);

        // Marked on the cooking day by a member of the plan: the tick shows for the whole plan.
        await SaveAsync(_robin, Today, [_robinId]);
        Assert.True((await WeekKit.ListAsync(_mia, _home)).Single(row => row.Id == meal.Id).MarkedCooked);
        Assert.True((await WeekKit.ListAsync(_robin, _home)).Single(row => row.Id == meal.Id).MarkedCooked);

        // A stranger's mark counts for no plan.
        var other = await _app.AddPlainRecipeAsync(_dirkId, "Other soup");
        var ownMeal = await WeekKit.AddAsync(_mia, WeekKit.Request(null, other, Today));
        await SaveAsync(_dirk, Today, [_dirkId], other);
        Assert.False((await WeekKit.ListAsync(_mia, null)).Single(row => row.Id == ownMeal.Id).MarkedCooked);
        await SaveAsync(_mia, Today, [_miaId], other);
        Assert.True((await WeekKit.ListAsync(_mia, null)).Single(row => row.Id == ownMeal.Id).MarkedCooked);
    }

    [Fact]
    public async Task ListLastDayEaten_FollowsThePick_AndOldRowsCountForNothing()
    {
        var other = await _app.AddPlainRecipeAsync(_dirkId, "Other soup");
        await SaveAsync(_mia, Today, [_miaId]);
        await SaveAsync(_robin, Today.AddDays(-1), [_robinId], other);
        // A row outside the 12 months, not swept yet: it counts for nothing.
        await _app.WithDatabaseAsync(async database =>
        {
            database.CookedMeals.Add(new CookedMeal { RecipeId = other, UserId = _miaId, Day = Today.AddMonths(-13) });
            await database.SaveChangesAsync(Token);
            return 0;
        });

        var onlyMe = await _mia.ListAsync("?eating=me");
        Assert.Equal(Today, onlyMe.Single(row => row.Id == _recipe).LastDayEaten);
        // Robin's row on the other recipe is not in Mia's audience, and Mia's own row on it is outside the 12 months.
        Assert.Null(onlyMe.Single(row => row.Id == other).LastDayEaten);

        var group = await _mia.ListAsync("?eating=g" + _home);
        Assert.Equal(Today, group.Single(row => row.Id == _recipe).LastDayEaten);
        Assert.Equal(Today.AddDays(-1), group.Single(row => row.Id == other).LastDayEaten);

        // Robin reads with only himself: Mia's mark on the recipe counts for nothing.
        var robinOnly = await _robin.ListAsync("?eating=me");
        Assert.Null(robinOnly.Single(row => row.Id == _recipe).LastDayEaten);
        Assert.Equal(Today.AddDays(-1), robinOnly.Single(row => row.Id == other).LastDayEaten);

        // A pick of people includes the caller: Robin reads with Mia picked.
        var picked = await _robin.ListAsync("?eating=u" + _miaId);
        Assert.Equal(Today, picked.Single(row => row.Id == _recipe).LastDayEaten);
        Assert.Equal(Today.AddDays(-1), picked.Single(row => row.Id == other).LastDayEaten);
    }

    // Food-rule sharing says whose rules count, not who ate: a member with it off counts in every cooked path.
    [Fact]
    public async Task FoodRuleSharingOff_TheMemberStillCountsForTheCookedMarks()
    {
        Assert.Equal(HttpStatusCode.OK, (await _robin.PutRulesAsync(new FoodRulesSave(null, Allergens.None, [], [], ShareWithGroups: false))).StatusCode);
        Assert.False((await _robin.GetRulesAsync()).ShareWithGroups);
        var meal = await WeekKit.AddAsync(_mia, WeekKit.Request(_home, _recipe, Today));

        // The sheet names him, by the group and by a pick of him.
        Assert.Contains(await PeopleAsync(_mia, "g" + _home), person => person.Id == _robinId);
        Assert.Contains(await PeopleAsync(_mia, "u" + _robinId), person => person.Id == _robinId);

        // Another member marks him, and his row alone counts for the list and the week tick.
        var row = Assert.Single((await SaveAsync(_mia, Today, [_robinId])).Added);
        Assert.Equal(Today, (await _mia.ListAsync("?eating=g" + _home)).Single(recipe => recipe.Id == _recipe).LastDayEaten);
        Assert.Equal(Today, (await _mia.ListAsync("?eating=u" + _robinId)).Single(recipe => recipe.Id == _recipe).LastDayEaten);
        Assert.True((await WeekKit.ListAsync(_mia, _home)).Single(planned => planned.Id == meal.Id).MarkedCooked);

        // Another member undoes it.
        Assert.Equal(HttpStatusCode.NoContent, (await UndoAsync(_mia, row)).StatusCode);
        Assert.Empty(await StoredAsync());
    }
}

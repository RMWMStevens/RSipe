using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib.Accounts;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using RSipe.Lib.Week;
using static RSipe.App.Tests.Support.WeekKit;

namespace RSipe.App.Tests;

// Who reads and changes which plan: a group's plan by its accepted members, an "Only me" plan by its owner. Also what goes
// with a group, a recipe and a member who leaves.
public sealed class WeekAccessTests : IAsyncLifetime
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
    private RecipeDetails _satay = null!;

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
        _satay = await PublishedRecipeAsync(_mia);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task GroupPlan_EveryAcceptedMemberSeesAndChangesAMealOfTheGroup()
    {
        var meal = await AddAsync(_mia, Request(_group, _satay.Id));

        Assert.Equal([meal.Id], (await ListAsync(_bas, _group)).Select(row => row.Id));
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_bas, meal.Id, Request(_group, _satay.Id, days: 2))).StatusCode);
        Assert.Equal(2, Assert.Single(await ListAsync(_mia, _group)).Days);
        Assert.Equal(HttpStatusCode.NoContent, (await _bas.DeleteAsync(WeekPaths.Meal(meal.Id), Token)).StatusCode);
        Assert.Empty(await ListAsync(_mia, _group));
    }

    [Fact]
    public async Task GroupPlan_AnOutsider_GetsNotFoundOnEveryCall_AndNothingChanges()
    {
        var meal = await AddAsync(_mia, Request(_group, _satay.Id));

        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.GetAsync(WeekPaths.Range(_group, Today, Today.AddDays(6)), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PostAsync(_cleo, Request(_group, _satay.Id))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(_cleo, meal.Id, Request(_group, _satay.Id, days: 3))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.DeleteAsync(WeekPaths.Meal(meal.Id), Token)).StatusCode);
        Assert.Equal(1, Assert.Single(await ListAsync(_mia, _group)).Days);
    }

    [Fact]
    public async Task GroupPlan_AnInvitedPerson_GetsNotFoundUntilTheyAccept()
    {
        var meal = await AddAsync(_mia, Request(_group, _satay.Id));
        await GroupKit.InviteAsync(_mia, _group, await _app.AddMemberAsync("Dan", "dan@example.com"), Token);
        var dan = _app.ClientWithSession(await _app.SignInAsync("dan@example.com"));

        Assert.Equal(HttpStatusCode.NotFound, (await dan.GetAsync(WeekPaths.Range(_group, Today, Today.AddDays(6)), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(dan, meal.Id, Request(_group, _satay.Id))).StatusCode);

        await GroupKit.AcceptAsync(dan, _group, Token);

        Assert.Equal([meal.Id], (await ListAsync(dan, _group)).Select(row => row.Id));
    }

    [Fact]
    public async Task OnlyMePlan_IsItsOwnersAlone_AndTheGroupPlanDoesNotShowIt()
    {
        var mine = await AddAsync(_mia, Request(null, _satay.Id));

        Assert.Empty(await ListAsync(_bas, null));
        Assert.Empty(await ListAsync(_mia, _group));
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(_bas, mine.Id, Request(null, _satay.Id, days: 2))).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _bas.DeleteAsync(WeekPaths.Meal(mine.Id), Token)).StatusCode);
        Assert.Single(await ListAsync(_mia, null));
    }

    [Fact]
    public async Task DeletingAGroup_DeletesItsMeals_AndKeepsTheOthers()
    {
        await AddAsync(_mia, Request(_group, _satay.Id));
        var mine = await AddAsync(_mia, Request(null, _satay.Id));

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(GroupPaths.Group(_group), Token)).StatusCode);

        Assert.Equal([mine.Id], await _app.WithDatabaseAsync(database => database.PlannedMeals.Select(meal => meal.Id).ToListAsync(Token)));
    }

    [Fact]
    public async Task DeletingARecipe_DeletesItsMeals_WithTheirFrozenIngredients()
    {
        await AddAsync(_mia, Request(_group, _satay.Id, frozen: [_satay.Ingredients[0].Ingredient.Id]));

        Assert.Equal(HttpStatusCode.NoContent, (await RecipeApiKit.DeleteAsync(_mia, _satay.Id)).StatusCode);

        Assert.Equal((0, 0), await _app.WithDatabaseAsync(async database => (await database.PlannedMeals.CountAsync(Token), await database.PlannedMealFrozen.CountAsync(Token))));
    }

    [Fact]
    public async Task LeavingTheApp_DeletesTheMembersOwnPlan_AndKeepsTheGroupsMeals()
    {
        await AddAsync(_bas, Request(null, _satay.Id));
        var shared = await AddAsync(_bas, Request(_group, _satay.Id));

        Assert.Equal(HttpStatusCode.NoContent, (await _bas.DeleteAsync(AccountPaths.Me, Token)).StatusCode);

        Assert.Equal([shared.Id], await _app.WithDatabaseAsync(database => database.PlannedMeals.Select(meal => meal.Id).ToListAsync(Token)));
    }

    [Fact]
    public async Task ARecipeThatIsADraftAgain_StaysInThePlan_AndTheMealCanStillBeDeleted()
    {
        var meal = await AddAsync(_mia, Request(null, _satay.Id));
        await _app.WithDatabaseAsync(async database =>
        {
            await database.Recipes.Where(recipe => recipe.Id == _satay.Id).ExecuteUpdateAsync(set => set.SetProperty(recipe => recipe.PublishedAt, (DateTime?)null), Token);
            return 0;
        });

        Assert.Single(await ListAsync(_mia, null));
        Assert.Equal(HttpStatusCode.OK, (await PutAsync(_mia, meal.Id, Request(null, _satay.Id, days: 2))).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(WeekPaths.Meal(meal.Id), Token)).StatusCode);
    }
}

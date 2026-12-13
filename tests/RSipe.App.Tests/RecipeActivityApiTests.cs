using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Tests;

// Views and pins: POST /api/v1/recipes/{id}/views, PUT and DELETE /api/v1/recipes/{id}/pin, and what the list and the
// read call say about them.
public sealed class RecipeActivityApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";

    private static readonly DateTime Created = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private int _miaId;
    private int _basId;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _basId = await _app.AddMemberAsync("Bas", Bas);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _bas = _app.ClientWithSession(await _app.SignInAsync(Bas));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<int> AddRecipeAsync(int author, string name, bool published = true, int minutesAfterStart = 0) =>
        _app.WithDatabaseAsync(async database =>
        {
            var created = Created.AddMinutes(minutesAfterStart);
            var recipe = new Recipe
            {
                AuthorId = author,
                Name = name,
                NameNormalized = TextNormalizer.Normalize(name),
                Types = RecipeTypes.Dinner,
                YieldAmount = 4,
                CreatedAt = created,
                UpdatedAt = created,
                PublishedAt = published ? created.AddMinutes(5) : null,
                Version = 1,
            };
            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return recipe.Id;
        });

    private static Task<HttpResponseMessage> ViewAsync(HttpClient client, int id) => client.PostAsync(RecipePaths.Views(id), null, Token);

    private static Task<HttpResponseMessage> PinAsync(HttpClient client, int id) => client.PutAsync(RecipePaths.Pin(id), null, Token);

    private static Task<HttpResponseMessage> UnpinAsync(HttpClient client, int id) => client.DeleteAsync(RecipePaths.Pin(id), Token);

    private static async Task<RecipeSummary> ListedAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipes, RSipeJsonContext.Default.RecipeSummaryArray, Token))!.Single(recipe => recipe.Id == id);

    private Task<int> RowsAsync(Func<DAL.RSipeDbContext, Task<int>> count) => _app.WithDatabaseAsync(count);

    [Fact]
    public async Task View_TwoCallsOnOneDay_CountOnce_AndMoveTheLastOpening()
    {
        var id = await AddRecipeAsync(_basId, "Soup");

        Assert.Equal(HttpStatusCode.NoContent, (await ViewAsync(_mia, id)).StatusCode);
        var first = await ListedAsync(_mia, id);
        _app.Clock.Advance(TimeSpan.FromHours(2));
        Assert.Equal(HttpStatusCode.NoContent, (await ViewAsync(_mia, id)).StatusCode);
        var second = await ListedAsync(_mia, id);

        Assert.Equal(1, first.Views);
        Assert.Equal(1, second.Views);
        Assert.Equal(new DateTime(2026, 12, 8, 9, 0, 0), first.LastOpenedAt);
        Assert.Equal(new DateTime(2026, 12, 8, 11, 0, 0), second.LastOpenedAt);
    }

    [Fact]
    public async Task View_TheNextDay_CountsAgain()
    {
        var id = await AddRecipeAsync(_basId, "Soup");

        await ViewAsync(_mia, id);
        // 09:00 UTC on the 8th, so 20 hours later is the 9th.
        _app.Clock.Advance(TimeSpan.FromHours(20));
        await ViewAsync(_mia, id);

        Assert.Equal(2, (await ListedAsync(_mia, id)).Views);
    }

    [Fact]
    public async Task View_AnotherMember_CountsApart_AndSeesOnlyTheirOwnLastOpening()
    {
        var id = await AddRecipeAsync(_basId, "Soup");

        await ViewAsync(_mia, id);
        await ViewAsync(_bas, id);
        await ViewAsync(_bas, id);

        var forMia = await ListedAsync(_mia, id);
        var forBas = await ListedAsync(_bas, id);
        Assert.Equal(2, forMia.Views);
        Assert.Equal(2, forBas.Views);
        Assert.NotNull(forMia.LastOpenedAt);
        Assert.NotNull(forBas.LastOpenedAt);
        var other = await AddRecipeAsync(_basId, "Stew");
        Assert.Null((await ListedAsync(_mia, other)).LastOpenedAt);
    }

    [Fact]
    public async Task View_OfAnOwnDraft_Counts()
    {
        var id = await AddRecipeAsync(_miaId, "Draft soup", published: false);

        Assert.Equal(HttpStatusCode.NoContent, (await ViewAsync(_mia, id)).StatusCode);

        Assert.Equal(1, (await ListedAsync(_mia, id)).Views);
    }

    [Fact]
    public async Task View_OfSomeoneElsesDraftOrAMissingRecipe_Gives404AndStoresNothing()
    {
        var draft = await AddRecipeAsync(_basId, "Bas draft", published: false);

        Assert.Equal(HttpStatusCode.NotFound, (await ViewAsync(_mia, draft)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await ViewAsync(_mia, 9999)).StatusCode);

        Assert.Equal(0, await RowsAsync(database => database.RecipeViews.CountAsync(Token)));
    }

    [Fact]
    public async Task Read_TheRecipeCall_CountsNoView()
    {
        var id = await AddRecipeAsync(_basId, "Soup");

        Assert.Equal(HttpStatusCode.OK, (await _mia.GetAsync(RecipePaths.Recipe(id), Token)).StatusCode);

        Assert.Equal(0, await RowsAsync(database => database.RecipeViews.CountAsync(Token)));
        Assert.Equal(0, (await ListedAsync(_mia, id)).Views);
    }

    [Fact]
    public async Task Pin_TwiceAndUnpinTwice_AreSafe_AndKeepTheFirstTime()
    {
        var id = await AddRecipeAsync(_basId, "Soup");

        Assert.Equal(HttpStatusCode.NoContent, (await PinAsync(_mia, id)).StatusCode);
        var first = (await ListedAsync(_mia, id)).PinnedAt;
        _app.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(HttpStatusCode.NoContent, (await PinAsync(_mia, id)).StatusCode);

        Assert.Equal(first, (await ListedAsync(_mia, id)).PinnedAt);
        Assert.Equal(1, await RowsAsync(database => database.RecipePins.CountAsync(Token)));

        Assert.Equal(HttpStatusCode.NoContent, (await UnpinAsync(_mia, id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await UnpinAsync(_mia, id)).StatusCode);
        Assert.Null((await ListedAsync(_mia, id)).PinnedAt);
    }

    [Fact]
    public async Task Pin_IsPerMember_InTheListAndInTheReadCall()
    {
        var id = await AddRecipeAsync(_basId, "Soup");

        await PinAsync(_mia, id);

        Assert.NotNull((await ListedAsync(_mia, id)).PinnedAt);
        Assert.Null((await ListedAsync(_bas, id)).PinnedAt);
        Assert.True((await ReadAsync(_mia, id)).IsPinned);
        Assert.False((await ReadAsync(_bas, id)).IsPinned);

        await UnpinAsync(_mia, id);
        Assert.False((await ReadAsync(_mia, id)).IsPinned);
    }

    [Fact]
    public async Task Pin_AnOwnDraftWorks_SomeoneElsesDraftGives404()
    {
        var own = await AddRecipeAsync(_miaId, "My draft", published: false);
        var other = await AddRecipeAsync(_basId, "Bas draft", published: false);

        Assert.Equal(HttpStatusCode.NoContent, (await PinAsync(_mia, own)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PinAsync(_mia, other)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PinAsync(_mia, 9999)).StatusCode);

        Assert.Equal(1, await RowsAsync(database => database.RecipePins.CountAsync(Token)));
    }

    [Fact]
    public async Task Unpin_DeletesOnlyTheCallersOwnPin()
    {
        var id = await AddRecipeAsync(_basId, "Soup");
        await PinAsync(_mia, id);
        await PinAsync(_bas, id);

        await UnpinAsync(_mia, id);

        Assert.Null((await ListedAsync(_mia, id)).PinnedAt);
        Assert.NotNull((await ListedAsync(_bas, id)).PinnedAt);
    }

    [Fact]
    public async Task Calls_NeedASignedInMember()
    {
        var id = await AddRecipeAsync(_basId, "Soup");
        using var nobody = _app.NewClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await ViewAsync(nobody, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await PinAsync(nobody, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await UnpinAsync(nobody, id)).StatusCode);
    }

    [Fact]
    public async Task List_ListedAtIsThePublishedTime_AndTheCreatedTimeOfADraft_AndTheOrderStaysNewestFirst()
    {
        var published = await AddRecipeAsync(_miaId, "Published", published: true, minutesAfterStart: 10);
        var draft = await AddRecipeAsync(_miaId, "Draft", published: false, minutesAfterStart: 30);
        var older = await AddRecipeAsync(_miaId, "Older", published: true, minutesAfterStart: 0);

        var list = (await _mia.GetFromJsonAsync(RecipePaths.Recipes, RSipeJsonContext.Default.RecipeSummaryArray, Token))!;

        Assert.Equal([draft, published, older], list.Select(recipe => recipe.Id));
        Assert.Equal(Created.AddMinutes(15), list.Single(recipe => recipe.Id == published).ListedAt);
        Assert.Equal(Created.AddMinutes(30), list.Single(recipe => recipe.Id == draft).ListedAt);
    }

    [Fact]
    public async Task Leave_DeletesTheMembersViewsAndPins_KeepsTheOthers()
    {
        var id = await AddRecipeAsync(_basId, "Soup");
        await ViewAsync(_mia, id);
        await ViewAsync(_bas, id);
        await PinAsync(_mia, id);
        await PinAsync(_bas, id);

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(AccountPaths.Me, Token)).StatusCode);

        await _app.WithDatabaseAsync(async database =>
        {
            Assert.Empty(await database.RecipeViews.Where(view => view.UserId == _miaId).ToListAsync(Token));
            Assert.Empty(await database.RecipePins.Where(pin => pin.UserId == _miaId).ToListAsync(Token));
            Assert.Equal(1, await database.RecipeViews.CountAsync(view => view.UserId == _basId, Token));
            Assert.Equal(1, await database.RecipePins.CountAsync(pin => pin.UserId == _basId, Token));
            return 0;
        });
    }

    [Fact]
    public async Task DeletingARecipe_DeletesItsViewsAndPins()
    {
        var id = await AddRecipeAsync(_miaId, "Soup");
        await ViewAsync(_bas, id);
        await PinAsync(_bas, id);

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(RecipePaths.Recipe(id), Token)).StatusCode);

        Assert.Equal(0, await RowsAsync(database => database.RecipeViews.CountAsync(Token)));
        Assert.Equal(0, await RowsAsync(database => database.RecipePins.CountAsync(Token)));
    }

    private static async Task<RecipeDetails> ReadAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(id), RSipeJsonContext.Default.RecipeDetails, Token))!;
}

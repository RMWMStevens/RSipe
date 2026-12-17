using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

// Adding someone else's recipe to my own recipes: PUT and DELETE /api/v1/recipes/{id}/add, and the start screen's list
// (by=home) with it. Mia, Bas and Cleo share no group, so each one's recipes are on Find for the others, not on their start screen.
public sealed class RecipeAddApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";
    private const string Cleo = "cleo@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private HttpClient _cleo = null!;
    private int _miaId;
    private int _basId;
    private int _cleoId;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _basId = await _app.AddMemberAsync("Bas", Bas);
        _cleoId = await _app.AddMemberAsync("Cleo", Cleo);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _bas = _app.ClientWithSession(await _app.SignInAsync(Bas));
        _cleo = _app.ClientWithSession(await _app.SignInAsync(Cleo));
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<int> AddRecipeAsync(int author, string name, bool published = true) => _app.AddPlainRecipeAsync(author, name, published);

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, int id) => client.PutAsync(RecipePaths.Add(id), null, Token);

    private static Task<HttpResponseMessage> RemoveAsync(HttpClient client, int id) => client.DeleteAsync(RecipePaths.Add(id), Token);

    private static Task<HttpResponseMessage> PinAsync(HttpClient client, int id) => client.PutAsync(RecipePaths.Pin(id), null, Token);

    private static async Task<RecipeSummary[]> HomeAsync(HttpClient client) =>
        (await client.GetFromJsonAsync($"{RecipePaths.Recipes}?by=home", RSipeJsonContext.Default.RecipeSummaryArray, Token))!;

    private Task<List<int>> AddersAsync() =>
        _app.WithDatabaseAsync(database => database.RecipeAdds.OrderBy(add => add.UserId).Select(add => add.UserId).ToListAsync(Token));

    private static async Task<bool> IsAddedAsync(HttpClient client, int id) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(id), RSipeJsonContext.Default.RecipeDetails, Token))!.IsAdded;

    [Fact]
    public async Task Details_IsAdded_IsTrueOnlyForTheMemberWhoAddedIt()
    {
        var id = await AddRecipeAsync(_cleoId, "Cleo soup");
        Assert.False(await IsAddedAsync(_mia, id));

        await AddAsync(_mia, id);

        Assert.True(await IsAddedAsync(_mia, id));
        Assert.False(await IsAddedAsync(_bas, id));
        Assert.False(await IsAddedAsync(_cleo, id));

        await RemoveAsync(_mia, id);

        Assert.False(await IsAddedAsync(_mia, id));
    }

    [Fact]
    public async Task Details_IsAdded_IsFalseOnMyOwnRecipe()
    {
        var own = await AddRecipeAsync(_miaId, "Mia soup");

        Assert.False(await IsAddedAsync(_mia, own));
    }

    [Fact]
    public async Task Add_PutsSomeoneElsesRecipeOnMyHomeList_WithItsCooksName_NotOnTheOthersLists()
    {
        var id = await AddRecipeAsync(_cleoId, "Cleo soup");
        Assert.DoesNotContain(await HomeAsync(_mia), recipe => recipe.Id == id);

        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(_mia, id)).StatusCode);

        var added = Assert.Single(await HomeAsync(_mia), recipe => recipe.Id == id);
        Assert.Equal("Cleo", added.AuthorName);
        Assert.False(added.IsMine);
        Assert.False(added.IsPinned);
        Assert.DoesNotContain(await HomeAsync(_bas), recipe => recipe.Id == id);
    }

    [Fact]
    public async Task Add_TwiceAndRemoveTwice_AreSafe_AndKeepTheFirstTime()
    {
        var id = await AddRecipeAsync(_cleoId, "Cleo soup");

        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(_mia, id)).StatusCode);
        var first = await _app.WithDatabaseAsync(database => database.RecipeAdds.Select(add => add.AddedAt).SingleAsync(Token));
        _app.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(HttpStatusCode.NoContent, (await AddAsync(_mia, id)).StatusCode);

        Assert.Equal(first, await _app.WithDatabaseAsync(database => database.RecipeAdds.Select(add => add.AddedAt).SingleAsync(Token)));

        Assert.Equal(HttpStatusCode.NoContent, (await RemoveAsync(_mia, id)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await RemoveAsync(_mia, id)).StatusCode);
        Assert.DoesNotContain(await HomeAsync(_mia), recipe => recipe.Id == id);
    }

    [Fact]
    public async Task Add_MyOwnRecipe_IsRefused()
    {
        var own = await AddRecipeAsync(_miaId, "Mia soup");
        var draft = await AddRecipeAsync(_miaId, "Mia draft", published: false);

        Assert.Equal(HttpStatusCode.Forbidden, (await AddAsync(_mia, own)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await AddAsync(_mia, draft)).StatusCode);

        Assert.Empty(await AddersAsync());
    }

    [Fact]
    public async Task Add_ARecipeTheCallerCannotSee_Gives404()
    {
        var draft = await AddRecipeAsync(_cleoId, "Cleo draft", published: false);

        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(_mia, draft)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(_mia, 9999)).StatusCode);

        Assert.Empty(await AddersAsync());
    }

    [Fact]
    public async Task Remove_DeletesOnlyTheCallersOwnAdd()
    {
        var id = await AddRecipeAsync(_cleoId, "Cleo soup");
        await AddAsync(_mia, id);
        await AddAsync(_bas, id);

        await RemoveAsync(_mia, id);

        Assert.Equal([_basId], await AddersAsync());
        Assert.Contains(await HomeAsync(_bas), recipe => recipe.Id == id);
    }

    [Fact]
    public async Task Home_AnAddedRecipeThatIsPinnedToo_ListsOnce_AndStaysAfterTheUnpin()
    {
        var id = await AddRecipeAsync(_cleoId, "Cleo soup");
        await AddAsync(_mia, id);
        await PinAsync(_mia, id);

        Assert.True(Assert.Single(await HomeAsync(_mia), recipe => recipe.Id == id).IsPinned);

        await _mia.DeleteAsync(RecipePaths.Pin(id), Token);

        Assert.False(Assert.Single(await HomeAsync(_mia), recipe => recipe.Id == id).IsPinned);
    }

    [Fact]
    public async Task Remove_LeavesHomeAtTheNextList_ExceptWhileTheRecipeIsPinned()
    {
        var id = await AddRecipeAsync(_cleoId, "Cleo soup");
        await AddAsync(_mia, id);
        await PinAsync(_mia, id);

        await RemoveAsync(_mia, id);
        Assert.Contains(await HomeAsync(_mia), recipe => recipe.Id == id);

        await _mia.DeleteAsync(RecipePaths.Pin(id), Token);
        Assert.DoesNotContain(await HomeAsync(_mia), recipe => recipe.Id == id);
    }

    [Fact]
    public async Task Calls_NeedASignedInMember()
    {
        var id = await AddRecipeAsync(_cleoId, "Cleo soup");
        using var nobody = _app.NewClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await AddAsync(nobody, id)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await RemoveAsync(nobody, id)).StatusCode);
    }

    [Fact]
    public async Task Leave_DeletesTheMembersAdds_KeepsTheOthers()
    {
        var id = await AddRecipeAsync(_cleoId, "Cleo soup");
        await AddAsync(_mia, id);
        await AddAsync(_bas, id);

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(AccountPaths.Me, Token)).StatusCode);

        Assert.Equal([_basId], await AddersAsync());
    }

    [Fact]
    public async Task DeletingTheRecipe_DeletesItsAdds()
    {
        var id = await AddRecipeAsync(_cleoId, "Cleo soup");
        await AddAsync(_mia, id);

        Assert.Equal(HttpStatusCode.NoContent, (await _cleo.DeleteAsync(RecipePaths.Recipe(id), Token)).StatusCode);

        Assert.Empty(await AddersAsync());
    }
}

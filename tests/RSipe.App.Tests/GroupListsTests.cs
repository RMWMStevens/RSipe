using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.App.Tests;

// What groups do to the start screen and the Find page: members who share a group with me are on my start
// screen, everyone else is on Find. Members A (Mia), B (Bas), C (Cleo), D (Dirk); group "Home" is A and B, "Family"
// is A and D, and C is in none.
public sealed class GroupListsTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";
    private const string Cleo = "cleo@example.com";
    private const string Dirk = "dirk@example.com";

    private static readonly DateTime Created = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private int _miaId;
    private int _basId;
    private int _cleoId;
    private int _dirkId;
    private int _home;
    private int _family;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _basId = await _app.AddMemberAsync("Bas", Bas);
        _cleoId = await _app.AddMemberAsync("Cleo", Cleo);
        _dirkId = await _app.AddMemberAsync("Dirk", Dirk);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _bas = _app.ClientWithSession(await _app.SignInAsync(Bas));

        await AddRecipeAsync(_miaId, "Mia 1");
        await AddRecipeAsync(_miaId, "Mia 2");
        await AddRecipeAsync(_miaId, "Mia draft", published: false);
        await AddRecipeAsync(_basId, "Bas 1");
        await AddRecipeAsync(_basId, "Bas 2");
        await AddRecipeAsync(_basId, "Bas draft", published: false);
        var cleoPinned = await AddRecipeAsync(_cleoId, "Cleo pork");
        await AddRecipeAsync(_cleoId, "Cleo bread");
        await AddRecipeAsync(_dirkId, "Dirk 1");

        _home = await CreateAsync(_mia, "Home");
        await AddAsync(_mia, _home, _basId);
        _family = await CreateAsync(_mia, "Family");
        await AddAsync(_mia, _family, _dirkId);
        Assert.Equal(HttpStatusCode.NoContent, (await _mia.PutAsync(RecipePaths.Pin(cleoPinned), null, Token)).StatusCode);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<int> AddRecipeAsync(int author, string name, bool published = true) =>
        _app.WithDatabaseAsync(async database =>
        {
            var recipe = new Recipe
            {
                AuthorId = author,
                Name = name,
                NameNormalized = TextNormalizer.Normalize(name),
                Types = RecipeTypes.Dinner,
                YieldAmount = 4,
                CreatedAt = Created,
                UpdatedAt = Created,
                PublishedAt = published ? Created.AddMinutes(5) : null,
                Version = 1,
            };
            database.Recipes.Add(recipe);
            await database.SaveChangesAsync(Token);
            return recipe.Id;
        });

    private static async Task<int> CreateAsync(HttpClient client, string name) =>
        (await (await client.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest(name), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, int group, int userId) =>
        client.PostAsJsonAsync(GroupPaths.Group(group) + "/members", new AddMemberRequest(userId), RSipeJsonContext.Default.AddMemberRequest, Token);

    private static async Task<string[]> NamesAsync(HttpClient client, string query) =>
        [.. (await client.GetFromJsonAsync(RecipePaths.Recipes + query, RSipeJsonContext.Default.RecipeSummaryArray, Token))!.Select(recipe => recipe.Name).Order()];

    private static async Task<string[]> CooksAsync(HttpClient client) =>
        [.. (await client.GetFromJsonAsync(RecipePaths.Cooks, RSipeJsonContext.Default.CookArray, Token))!.Select(cook => cook.Name)];

    [Fact]
    public async Task Home_HoldsMyRecipes_MyPins_AndThePublishedOnesOfMyGroupmates()
    {
        Assert.Equal(["Bas 1", "Bas 2", "Cleo pork", "Dirk 1", "Mia 1", "Mia 2", "Mia draft"], await NamesAsync(_mia, "?by=home"));
    }

    [Fact]
    public async Task Home_ForAMemberOfOneGroup_HoldsOnlyThatGroupsPublishedRecipes()
    {
        // Bas shares "Home" with Mia: Mia's draft and Dirk's recipe are not his.
        Assert.Equal(["Bas 1", "Bas 2", "Bas draft", "Mia 1", "Mia 2"], await NamesAsync(_bas, "?by=home"));
    }

    [Fact]
    public async Task Home_Search_StaysInsideTheHomeSet()
    {
        Assert.Equal(["Bas 1", "Bas 2"], await NamesAsync(_mia, "?by=home&q=bas"));
        Assert.Empty(await NamesAsync(_mia, "?by=home&q=bread"));
    }

    [Fact]
    public async Task Find_HoldsThePublishedRecipesOfMembersInNoneOfMyGroups()
    {
        Assert.Equal(["Cleo bread", "Cleo pork"], await NamesAsync(_mia, "?by=others"));
        Assert.Equal(["Cleo bread", "Cleo pork", "Dirk 1"], await NamesAsync(_bas, "?by=others"));
        Assert.Equal(["Cleo"], await CooksAsync(_mia));
        Assert.Equal(["Cleo", "Dirk"], await CooksAsync(_bas));
    }

    [Fact]
    public async Task ACallWithoutBy_StillGivesEveryVisibleRecipe()
    {
        // The 7 published recipes and Mia's own draft; not Bas's draft.
        Assert.Equal(8, (await NamesAsync(_mia, "")).Length);
    }

    [Fact]
    public async Task LeavingAGroup_MovesItsMembersRecipesFromHomeToFind_OnTheNextCall()
    {
        Assert.Contains("Dirk 1", await NamesAsync(_mia, "?by=home"));

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(GroupPaths.Mine(_family), Token)).StatusCode);

        Assert.DoesNotContain("Dirk 1", await NamesAsync(_mia, "?by=home"));
        Assert.Contains("Dirk 1", await NamesAsync(_mia, "?by=others"));
        Assert.Equal(["Cleo", "Dirk"], await CooksAsync(_mia));
    }

    [Fact]
    public async Task AGroupmateInTwoSharedGroups_CountsOnce()
    {
        // Bas is in "Family" now too: Dirk is his groupmate through it, and Mia is one through two groups.
        await AddAsync(_mia, _family, _basId);

        var home = await NamesAsync(_bas, "?by=home");
        Assert.Contains("Dirk 1", home);
        Assert.Single(home, name => name == "Mia 1");
        Assert.Equal(["Cleo"], await CooksAsync(_bas));
    }

    [Fact]
    public async Task AMemberWhoLeavesTheApp_DropsOutOfEveryGroup_AndAGroupLeftEmptyIsDeleted()
    {
        var dirk = _app.ClientWithSession(await _app.SignInAsync(Dirk));
        var alone = await CreateAsync(dirk, "Alone");
        var shared = await CreateAsync(dirk, "Shared");
        await AddAsync(dirk, shared, _cleoId);

        Assert.Equal(HttpStatusCode.NoContent, (await dirk.DeleteAsync(AccountPaths.Me, Token)).StatusCode);

        await _app.WithDatabaseAsync(async database =>
        {
            Assert.Empty(await database.GroupMembers.Where(row => row.UserId == _dirkId).ToListAsync(Token));
            Assert.False(await database.Groups.AnyAsync(group => group.Id == alone, Token));
            // "Shared" keeps Cleo; "Family" keeps Mia.
            Assert.Equal([_cleoId], await database.GroupMembers.Where(row => row.GroupId == shared).Select(row => row.UserId).ToListAsync(Token));
            Assert.Equal([_miaId], await database.GroupMembers.Where(row => row.GroupId == _family).Select(row => row.UserId).ToListAsync(Token));
            return 0;
        });
        Assert.Contains("Dirk 1", await NamesAsync(_mia, "?by=others"));
    }

    [Fact]
    public async Task TheAdminRemovingAMember_TakesThemOutOfTheirGroups_Too()
    {
        var admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));

        Assert.Equal(HttpStatusCode.NoContent, (await admin.DeleteAsync(AccountPaths.Member(_basId), Token)).StatusCode);

        Assert.Equal(["Mia"], (await _mia.GetFromJsonAsync(GroupPaths.Group(_home), RSipeJsonContext.Default.GroupSummary, Token))!.Members.Select(member => member.Name));
    }
}

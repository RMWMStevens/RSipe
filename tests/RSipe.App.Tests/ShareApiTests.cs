using System.Buffers.Text;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Login;
using RSipe.App.Sharing;
using RSipe.App.Tests.Support;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;

namespace RSipe.App.Tests;

// The member API of the share link under /api/v1/recipes/{id}/share.
public sealed class ShareApiTests : IAsyncLifetime
{
    private const string Other = "Other cook";

    private readonly AppFactory _app = new();
    private HttpClient _author = null!;
    private HttpClient _other = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _author = _app.CreateClientFor(ShareKit.Cook);
        _other = _app.CreateClientFor(Other);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Theory]
    [InlineData("GET", "/api/v1/recipes/1/share")]
    [InlineData("POST", "/api/v1/recipes/1/share")]
    [InlineData("PUT", "/api/v1/recipes/1/share")]
    [InlineData("POST", "/api/v1/recipes/1/share/renew")]
    [InlineData("DELETE", "/api/v1/recipes/1/share")]
    public async Task Call_WithoutUser_Returns401(string method, string path)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), path);
        if (method is "POST" or "PUT" && !path.EndsWith("renew", StringComparison.Ordinal))
            request.Content = JsonContent.Create(new ShareLinkRequest(true), RSipeJsonContext.Default.ShareLinkRequest);

        var response = await _app.CreateClient().SendAsync(request, Token);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Make_PublishedRecipe_Returns201WithALinkOf128Bits()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);

        var response = await _author.MakeShareAsync(recipe.Id);
        var link = await ShareKit.ReadLinkAsync(response);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Matches(@"^http://localhost/r/[A-Za-z0-9_-]{22}$", link.Url);
        Assert.Equal(16, Base64Url.DecodeFromChars(ShareKit.CodeOf(link)).Length);
        Assert.True(link.ShowAuthor);
    }

    [Fact]
    public async Task Make_TwiceAndByAnotherMember_GivesEveryoneTheSameLink()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);

        var first = await _author.MakeLinkAsync(recipe.Id, showAuthor: false);
        var second = await _other.MakeShareAsync(recipe.Id, showAuthor: true);
        var read = await _other.GetShareAsync(recipe.Id);

        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(first, await ShareKit.ReadLinkAsync(second));
        Assert.Equal(first, await ShareKit.ReadLinkAsync(read));
    }

    [Fact]
    public async Task Make_ForTwoRecipes_GivesDifferentCodes()
    {
        var one = await ShareKit.CreatePublishedAsync(_author);
        var two = await ShareKit.CreatePublishedAsync(_author);

        Assert.NotEqual(ShareKit.CodeOf(await _author.MakeLinkAsync(one.Id)), ShareKit.CodeOf(await _author.MakeLinkAsync(two.Id)));
    }

    [Fact]
    public async Task Make_ByTwoMembersAtOnce_EndsWithOneLink_AndLogsNoError()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);

        var responses = await Task.WhenAll(Enumerable.Range(0, 6).Select(i => (i % 2 == 0 ? _author : _other).MakeShareAsync(recipe.Id)));

        Assert.All(responses, response => Assert.True(response.IsSuccessStatusCode, $"{(int)response.StatusCode}"));
        var codes = (await Task.WhenAll(responses.Select(ShareKit.ReadLinkAsync))).Select(ShareKit.CodeOf).Distinct().ToList();
        Assert.Single(codes);
        Assert.DoesNotContain(_app.Logs.Lines, line => line.StartsWith("Error Microsoft.EntityFrameworkCore", StringComparison.Ordinal));
        Assert.Equal(1, await _app.WithDatabaseAsync(database => database.ShareLinks.CountAsync(Token)));
    }

    [Fact]
    public async Task Make_WhenAnotherLinkIsSavedJustBefore_ReturnsThatLink()
    {
        // The competing link is saved after the orchestrator looked and found none, so only the unique index stops the insert.
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var authorId = await _app.WithDatabaseAsync(database => database.Recipes.Where(r => r.Id == recipe.Id).Select(r => r.AuthorId).SingleAsync(Token));
        var interceptor = new CompetingLinkInterceptor(_app, recipe.Id, authorId);
        var options = new DbContextOptionsBuilder<RSipeDbContext>().UseSqlite(_app.ConnectionString).AddInterceptors(interceptor).Options;
        await using var database = new RSipeDbContext(options);
        var shares = new ShareOrchestrator(database, TimeProvider.System, new RequestLimits(TimeProvider.System));

        var result = await shares.MakeAsync(recipe.Id, authorId, showAuthor: true, Token);

        Assert.True(interceptor.Fired);
        Assert.Equal(ShareOutcome.Ok, result.Outcome);
        Assert.Equal(interceptor.Code, result.Link!.Code);
        Assert.Equal(1, await _app.WithDatabaseAsync(db => db.ShareLinks.CountAsync(Token)));
    }

    [Fact]
    public async Task Make_OwnDraft_Returns409()
    {
        var draft = await ShareKit.CreateDraftAsync(_author);

        var response = await _author.MakeShareAsync(draft.Id);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.ShareLinks.CountAsync(Token)));
    }

    [Fact]
    public async Task EveryCall_ForSomeoneElsesDraft_Returns404()
    {
        var draft = await ShareKit.CreateDraftAsync(_author);

        Assert.Equal(HttpStatusCode.NotFound, (await _other.MakeShareAsync(draft.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _other.GetShareAsync(draft.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _other.SetShowAuthorAsync(draft.Id, false)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _other.RenewShareAsync(draft.Id)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _other.StopShareAsync(draft.Id)).StatusCode);
    }

    [Fact]
    public async Task Make_UnknownRecipe_Returns404()
    {
        Assert.Equal(HttpStatusCode.NotFound, (await _author.MakeShareAsync(9999)).StatusCode);
    }

    [Fact]
    public async Task Make_BodyNotJson_Returns400()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);

        var response = await _author.PostAsync(SharePaths.Share(recipe.Id), new StringContent("{\"showAuthor\":", System.Text.Encoding.UTF8, "application/json"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Get_RecipeWithoutLink_Returns404()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);

        Assert.Equal(HttpStatusCode.NotFound, (await _author.GetShareAsync(recipe.Id)).StatusCode);
    }

    [Fact]
    public async Task SetShowAuthor_ByAnyMember_ChangesTheSwitchForEveryone()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var link = await _author.MakeLinkAsync(recipe.Id, showAuthor: true);

        var changed = await _other.SetShowAuthorAsync(recipe.Id, false);

        Assert.Equal(HttpStatusCode.OK, changed.StatusCode);
        Assert.Equal(link with { ShowAuthor = false }, await ShareKit.ReadLinkAsync(changed));
        Assert.False((await ShareKit.ReadLinkAsync(await _author.GetShareAsync(recipe.Id))).ShowAuthor);
    }

    [Fact]
    public async Task SetShowAuthor_WithoutLink_Returns404()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);

        Assert.Equal(HttpStatusCode.NotFound, (await _author.SetShowAuthorAsync(recipe.Id, true)).StatusCode);
    }

    [Fact]
    public async Task Renew_GivesANewCode_KeepsTheSwitch_AndStopsTheOldCode()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var old = await _author.MakeLinkAsync(recipe.Id, showAuthor: false);

        var response = await _other.RenewShareAsync(recipe.Id);
        var renewed = await ShareKit.ReadLinkAsync(response);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.NotEqual(old.Url, renewed.Url);
        Assert.False(renewed.ShowAuthor);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.Visitor().GetAsync(ShareKit.PathOf(old), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _app.Visitor().GetAsync(ShareKit.PathOf(renewed), Token)).StatusCode);
        var stored = await _app.WithDatabaseAsync(database => database.ShareLinks.SingleAsync(Token));
        Assert.Equal(await _app.WithDatabaseAsync(database => database.Users.Where(u => u.DisplayName == Other).Select(u => u.Id).SingleAsync(Token)), stored.CreatedById);
    }

    [Fact]
    public async Task Renew_WithoutLink_Returns404()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);

        Assert.Equal(HttpStatusCode.NotFound, (await _author.RenewShareAsync(recipe.Id)).StatusCode);
    }

    [Fact]
    public async Task Stop_DeletesTheLink_AndTheCodeAnswers404AtOnce()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var link = await _author.MakeLinkAsync(recipe.Id);
        Assert.Equal(HttpStatusCode.OK, (await _app.Visitor().GetAsync(ShareKit.PathOf(link), Token)).StatusCode);

        var response = await _other.StopShareAsync(recipe.Id);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.Visitor().GetAsync(ShareKit.PathOf(link), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _author.GetShareAsync(recipe.Id)).StatusCode);
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.ShareLinks.CountAsync(Token)));
    }

    [Fact]
    public async Task Stop_WithoutLink_Returns204()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);

        Assert.Equal(HttpStatusCode.NoContent, (await _author.StopShareAsync(recipe.Id)).StatusCode);
    }

    [Fact]
    public async Task Stop_ThenMake_GivesANewCode()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var first = await _author.MakeLinkAsync(recipe.Id);
        await _author.StopShareAsync(recipe.Id);

        var second = await _author.MakeLinkAsync(recipe.Id);

        Assert.NotEqual(first.Url, second.Url);
    }

    [Fact]
    public async Task DeleteRecipe_DeletesItsLink_AndKeepsOthers()
    {
        var gone = await ShareKit.CreatePublishedAsync(_author);
        var kept = await ShareKit.CreatePublishedAsync(_author);
        var goneLink = await _author.MakeLinkAsync(gone.Id);
        var keptLink = await _author.MakeLinkAsync(kept.Id);

        var deleted = await _author.DeleteAsync(new Uri(RecipePaths.Recipe(gone.Id), UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.NoContent, deleted.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _app.Visitor().GetAsync(ShareKit.PathOf(goneLink), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await _app.Visitor().GetAsync(ShareKit.PathOf(keptLink), Token)).StatusCode);
        Assert.Equal(1, await _app.WithDatabaseAsync(database => database.ShareLinks.CountAsync(Token)));
    }

    [Fact]
    public async Task Page_AuthorAndLinkMakerLeft_Returns200()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var link = await _other.MakeLinkAsync(recipe.Id);
        await _app.WithDatabaseAsync(async database =>
        {
            foreach (var user in await database.Users.ToListAsync(Token))
            {
                user.DisplayName = "";
                user.LeftAt = DateTime.UtcNow;
            }

            await database.SaveChangesAsync(Token);
            return 0;
        });

        var page = await _app.Visitor().GetAsync(ShareKit.PathOf(link), Token);

        Assert.Equal(HttpStatusCode.OK, page.StatusCode);
    }

    [Fact]
    public async Task Make_ByAnotherMember_StoresWhoAndWhen()
    {
        var recipe = await ShareKit.CreatePublishedAsync(_author);
        var before = DateTime.UtcNow.AddSeconds(-1);

        await _other.MakeLinkAsync(recipe.Id);

        var stored = await _app.WithDatabaseAsync(database => database.ShareLinks.SingleAsync(Token));
        Assert.Equal(recipe.Id, stored.RecipeId);
        Assert.InRange(stored.CreatedAt, before, DateTime.UtcNow.AddSeconds(1));
        Assert.Equal(Other, await _app.WithDatabaseAsync(database => database.Users.Where(u => u.Id == stored.CreatedById).Select(u => u.DisplayName).SingleAsync(Token)));
        Assert.Equal(ShareLink.CodeLength, stored.Code.Length);
    }
}

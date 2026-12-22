using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Groups;
using RSipe.Lib.Recipes;
using RSipe.Lib.Sharing;

namespace RSipe.App.Tests;

// Personal notes on recipes: PUT and DELETE /api/v1/recipes/{id}/note, and the notes in the recipe read and the list.
// Cleo wrote the recipe. Mia and Bas are in the group "Home", Dirk is invited to it, and Cleo is in no group.
public sealed class PersonalNoteApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";
    private const string Cleo = "cleo@example.com";
    private const string Dirk = "dirk@example.com";
    private const string Admin = "boss@example.com";
    private const string Private = "Half the sambal for the kids";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private HttpClient _cleo = null!;
    private HttpClient _dirk = null!;
    private HttpClient _admin = null!;
    private int _miaId;
    private int _basId;
    private int _cleoId;
    private int _dirkId;
    private int _home;
    private int _recipe;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _basId = await _app.AddMemberAsync("Bas", Bas);
        _cleoId = await _app.AddMemberAsync("Cleo", Cleo);
        _dirkId = await _app.AddMemberAsync("Dirk", Dirk);
        await _app.AddMemberAsync("Boss", Admin, UserRole.Admin);
        _mia = _app.ClientWithSession(await _app.SignInAsync(Mia));
        _bas = _app.ClientWithSession(await _app.SignInAsync(Bas));
        _cleo = _app.ClientWithSession(await _app.SignInAsync(Cleo));
        _dirk = _app.ClientWithSession(await _app.SignInAsync(Dirk));
        _admin = _app.ClientWithSession(await _app.SignInAsync(Admin));
        _recipe = await _app.AddPlainRecipeAsync(_cleoId, "Cleo soup");

        _home = (await (await _mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest("Home"), RSipeJsonContext.Default.GroupRequest, Token))
            .Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;
        await GroupKit.JoinAsync(_mia, _bas, _home, _basId, Token);
        Assert.Equal(HttpStatusCode.OK, (await GroupKit.InviteAsync(_mia, _home, _dirkId, Token)).StatusCode);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private Task<HttpResponseMessage> PutAsync(HttpClient client, string text, bool forGroups = false, int? recipe = null) =>
        client.PutAsJsonAsync(RecipePaths.Note(recipe ?? _recipe), new PersonalNoteSave(text, forGroups), RSipeJsonContext.Default.PersonalNoteSave, Token);

    private async Task<PersonalNote[]> SaveAsync(HttpClient client, string text, bool forGroups = false, int? recipe = null)
    {
        var response = await PutAsync(client, text, forGroups, recipe);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.PersonalNoteArray, Token))!;
    }

    private async Task<RecipeDetails> ReadAsync(HttpClient client, int? recipe = null) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipe(recipe ?? _recipe), RSipeJsonContext.Default.RecipeDetails, Token))!;

    private async Task<(string? By, string Text)[]> NotesAsync(HttpClient client) =>
        [.. ((await ReadAsync(client)).Notes ?? []).Select(note => (note.By, note.Text))];

    private async Task<long> StampAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(RecipePaths.Recipes, RSipeJsonContext.Default.RecipeSummaryArray, Token))!
            .Single(recipe => recipe.Id == _recipe).NotesStamp;

    private Task<List<string>> StoredAsync() =>
        _app.WithDatabaseAsync(database => database.RecipeNotes.OrderBy(note => note.Id).Select(note => note.Text).ToListAsync(Token));

    [Fact]
    public async Task Save_KeepsLineBreaks_DropsInvisibleCharacters_AndIsOnlyForTheWriterByDefault()
    {
        // The body names no audience, so the default holds.
        var response = await _mia.PutAsync(RecipePaths.Note(_recipe), JsonContent.Create(new { text = "  Half\u200B the sambal\r\nfor the kids  " }), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var note = Assert.Single((await ReadAsync(_mia)).Notes!);
        Assert.Equal((null, "Half the sambal\nfor the kids", false), (note.By, note.Text, note.ForGroups));
    }

    [Theory]
    [InlineData("", "Required")]
    [InlineData(" \u200B ", "Required")]
    [InlineData(null, "TooLong")]
    public async Task Save_AnEmptyOrTooLongNote_IsRefusedWithTheFieldsError(string? text, string rule)
    {
        var response = await PutAsync(_mia, text ?? new string('a', PersonalNoteRules.TextMax + 1));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([rule], (await RecipeApiKit.ErrorsAsync(response))[PersonalNoteRules.Field]);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Save_TheLongestNote_IsKept()
    {
        var note = Assert.Single(await SaveAsync(_mia, new string('a', PersonalNoteRules.TextMax)));

        Assert.Equal(PersonalNoteRules.TextMax, note.Text.Length);
    }

    [Fact]
    public async Task APrivateNote_ReachesNobodyElse_NotTheAuthorAGroupmateTheAdminOrTheSharePage()
    {
        await SaveAsync(_mia, Private);

        Assert.Empty(await NotesAsync(_bas));
        Assert.Empty(await NotesAsync(_cleo));
        Assert.Empty(await NotesAsync(_admin));
        Assert.Equal(0, await StampAsync(_bas));
        Assert.Equal(0, await StampAsync(_cleo));
        Assert.Equal(0, await StampAsync(_admin));
        Assert.DoesNotContain("sambal", await SharePageAsync(), StringComparison.OrdinalIgnoreCase);
    }

    private async Task<string> SharePageAsync()
    {
        var response = await _cleo.PostAsJsonAsync(SharePaths.Share(_recipe), new ShareLinkRequest(true), RSipeJsonContext.Default.ShareLinkRequest, Token);
        var link = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ShareLinkInfo, Token))!;
        using var nobody = _app.NewClient();
        return await nobody.GetStringAsync(new Uri(link.Url).PathAndQuery, Token);
    }

    [Fact]
    public async Task ASharedNote_ShowsToAcceptedGroupmatesByName_NotToAnInvitedMemberOrAnOutsider()
    {
        await SaveAsync(_mia, Private, forGroups: true);

        Assert.Equal([("Mia", Private)], await NotesAsync(_bas));
        Assert.Empty(await NotesAsync(_dirk));
        Assert.Empty(await NotesAsync(_cleo));
        Assert.Empty(await NotesAsync(_admin));
        Assert.Equal(0, await StampAsync(_dirk));
        Assert.DoesNotContain("sambal", await SharePageAsync(), StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task ASharedNote_SetBackToOnlyMe_IsHiddenAtTheNextRead()
    {
        await SaveAsync(_mia, Private, forGroups: true);
        var shared = await StampAsync(_bas);

        await SaveAsync(_mia, Private);

        Assert.NotEqual(0, shared);
        Assert.Empty(await NotesAsync(_bas));
        Assert.Equal(0, await StampAsync(_bas));
    }

    [Fact]
    public async Task ASharedNote_OfAMemberWhoLeftTheGroup_IsHiddenAtTheNextRead()
    {
        await SaveAsync(_bas, Private, forGroups: true);
        Assert.Single(await NotesAsync(_mia));

        Assert.Equal(HttpStatusCode.NoContent, (await _bas.DeleteAsync(GroupPaths.Member(_home, _basId), Token)).StatusCode);

        Assert.Empty(await NotesAsync(_mia));
        Assert.Equal([(null, Private)], await NotesAsync(_bas));
    }

    [Fact]
    public async Task Notes_ComeWithTheOwnOneFirst_ThenByName()
    {
        await GroupKit.AcceptAsync(_dirk, _home, Token);
        await SaveAsync(_dirk, "from Dirk", forGroups: true);
        await SaveAsync(_bas, "from Bas", forGroups: true);

        var saved = await SaveAsync(_mia, "from Mia");

        Assert.Equal([null, "Bas", "Dirk"], saved.Select(note => note.By));
        Assert.Equal([(null, "from Mia"), ("Bas", "from Bas"), ("Dirk", "from Dirk")], await NotesAsync(_mia));
    }

    [Theory]
    [InlineData("see https://example.com/soup", "LinkInText")]
    [InlineData("mail jo@example.com", "EmailInText")]
    [InlineData("call 06 12345678", "PhoneInText")]
    public async Task ContactDetails_StayInAPrivateNote_AndAreRefusedInASharedOne(string text, string rule)
    {
        await SaveAsync(_mia, text);

        var response = await PutAsync(_mia, text, forGroups: true);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal([rule], (await RecipeApiKit.ErrorsAsync(response))[PersonalNoteRules.Field]);
        Assert.False(Assert.Single((await ReadAsync(_mia)).Notes!).ForGroups);
    }

    [Fact]
    public async Task ASecondSave_ReplacesTheNote_AndTheStampMoves()
    {
        await SaveAsync(_mia, "first");
        var first = await StampAsync(_mia);

        _app.Clock.Advance(TimeSpan.FromSeconds(1));
        await SaveAsync(_mia, "second");

        Assert.Equal(["second"], await StoredAsync());
        Assert.NotEqual(first, await StampAsync(_mia));
        // The device makes the same number from the notes it holds.
        Assert.Equal(PersonalNoteRules.Stamp((await ReadAsync(_mia)).Notes), await StampAsync(_mia));
    }

    [Fact]
    public async Task SavesAtTheSameTime_LeaveOneNote_AndNoError()
    {
        var saves = await Task.WhenAll(Enumerable.Range(1, 6).Select(number => PutAsync(_mia, $"note {number}")));

        Assert.All(saves, response => Assert.Equal(HttpStatusCode.OK, response.StatusCode));
        Assert.Single(await StoredAsync());
    }

    [Fact]
    public async Task ANote_ChangesNeitherTheVersionNorTheContentStamp()
    {
        var before = await ReadAsync(_cleo);

        await SaveAsync(_cleo, "mine");

        var after = await ReadAsync(_cleo);
        Assert.Equal((before.Version, before.ContentStamp), (after.Version, after.ContentStamp));
    }

    [Fact]
    public async Task Delete_RemovesOnlyTheCallersNote_AndAnswersTheOthers()
    {
        await SaveAsync(_mia, "from Mia");
        await SaveAsync(_bas, "from Bas", forGroups: true);

        var response = await _mia.DeleteAsync(RecipePaths.Note(_recipe), Token);
        var again = await _mia.DeleteAsync(RecipePaths.Note(_recipe), Token);

        var left = (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.PersonalNoteArray, Token))!;
        Assert.Equal("Bas", Assert.Single(left).By);
        Assert.Equal(HttpStatusCode.OK, again.StatusCode);
        Assert.Equal(["from Bas"], await StoredAsync());
    }

    [Fact]
    public async Task ADraft_AndARecipeThatIsNotThere_TakeNoNote()
    {
        var draft = await _app.AddPlainRecipeAsync(_miaId, "Mia draft", published: false);

        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(_mia, "a note", recipe: draft)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await PutAsync(_mia, "a note", recipe: draft + 100)).StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task Calls_NeedASignedInMember()
    {
        using var nobody = _app.NewClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await PutAsync(nobody, "a note")).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await nobody.DeleteAsync(RecipePaths.Note(_recipe), Token)).StatusCode);
    }

    [Fact]
    public async Task Leaving_DeletesTheMembersNotes_AndDeletingTheRecipeDeletesAllOfThem()
    {
        await SaveAsync(_mia, "from Mia");
        await SaveAsync(_bas, "from Bas");

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(AccountPaths.Me, Token)).StatusCode);
        Assert.Equal(["from Bas"], await StoredAsync());

        Assert.Equal(HttpStatusCode.NoContent, (await _cleo.DeleteAsync(RecipePaths.Recipe(_recipe), Token)).StatusCode);
        Assert.Empty(await StoredAsync());
    }

    [Fact]
    public async Task TheLog_HoldsNothingOfANote()
    {
        await SaveAsync(_mia, Private, forGroups: true);
        await ReadAsync(_bas);
        await PutAsync(_mia, "mail sambal@example.com", forGroups: true);
        await _mia.PutAsync(RecipePaths.Note(_recipe), new StringContent("{\"text\":\"sambal", System.Text.Encoding.UTF8, "application/json"), Token);
        await _mia.DeleteAsync(RecipePaths.Note(_recipe), Token);

        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains("sambal", StringComparison.OrdinalIgnoreCase));
        Assert.Contains(_app.Logs.Lines, line => line.Contains("EmailInText", StringComparison.Ordinal));
    }
}

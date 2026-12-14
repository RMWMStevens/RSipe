using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Groups;

namespace RSipe.App.Tests;

// The groups API at /api/v1/groups and the member names at /api/v1/members.
public sealed class GroupsApiTests : IAsyncLifetime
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

    private static async Task<GroupSummary> CreateAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest(name), RSipeJsonContext.Default.GroupRequest, Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!;
    }

    private static Task<HttpResponseMessage> AddAsync(HttpClient client, int group, int userId) =>
        client.PostAsJsonAsync(GroupPaths.MembersOf(group), new AddMemberRequest(userId), RSipeJsonContext.Default.AddMemberRequest, Token);

    private static async Task<GroupSummary[]> ListAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(GroupPaths.Groups, RSipeJsonContext.Default.GroupSummaryArray, Token))!;

    private static async Task<string[]> MemberNamesOfAsync(HttpClient client, int group) =>
        [.. (await client.GetFromJsonAsync(GroupPaths.Group(group), RSipeJsonContext.Default.GroupSummary, Token))!.Members.Select(member => member.Name)];

    [Fact]
    public async Task Create_MakesTheCallerTheOnlyMember_AndTrimsTheName()
    {
        var group = await CreateAsync(_mia, "  Home  ");

        Assert.Equal("Home", group.Name);
        Assert.Equal([new GroupMemberName(_miaId, "Mia")], group.Members);
        Assert.Equal([group.Id], (await ListAsync(_mia)).Select(row => row.Id));
        Assert.Empty(await ListAsync(_bas));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Create_WithAnEmptyName_Returns400(string name)
    {
        var response = await _mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest(name), RSipeJsonContext.Default.GroupRequest, Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await ListAsync(_mia));
    }

    [Fact]
    public async Task Create_NameLength_ThatFitsIsAccepted_AndOneMoreIsRefused()
    {
        var fits = await CreateAsync(_mia, new string('a', GroupRules.NameMax));
        var tooLong = await _mia.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest(new string('a', GroupRules.NameMax + 1)), RSipeJsonContext.Default.GroupRequest, Token);

        Assert.Equal(GroupRules.NameMax, fits.Name.Length);
        Assert.Equal(HttpStatusCode.BadRequest, tooLong.StatusCode);
    }

    [Fact]
    public async Task Create_TwoGroupsWithTheSameName_AreAllowed()
    {
        await CreateAsync(_mia, "Home");
        await CreateAsync(_mia, "Home");

        Assert.Equal(2, (await ListAsync(_mia)).Length);
    }

    [Fact]
    public async Task EveryGroupCall_ByANonMember_Returns404()
    {
        var group = await CreateAsync(_mia, "Home");
        await GroupKit.JoinAsync(_mia, _bas, group.Id, _basId, Token);

        // Cleo is not in it.
        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.GetAsync(GroupPaths.Group(group.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.PutAsJsonAsync(GroupPaths.Group(group.Id), new GroupRequest("Mine"), RSipeJsonContext.Default.GroupRequest, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await AddAsync(_cleo, group.Id, _cleoId)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.DeleteAsync(GroupPaths.Member(group.Id, _basId), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.DeleteAsync(GroupPaths.Mine(group.Id), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.DeleteAsync(GroupPaths.Group(group.Id), Token)).StatusCode);
        // No such group: the same answer.
        Assert.Equal(HttpStatusCode.NotFound, (await _cleo.GetAsync(GroupPaths.Group(group.Id + 100), Token)).StatusCode);

        var after = await _mia.GetFromJsonAsync(GroupPaths.Group(group.Id), RSipeJsonContext.Default.GroupSummary, Token);
        Assert.Equal("Home", after!.Name);
        Assert.Equal(["Bas", "Mia"], after.Members.Select(member => member.Name));
    }

    [Fact]
    public async Task Rename_ChangesTheName_ForEveryMember()
    {
        var group = await CreateAsync(_mia, "Home");
        await GroupKit.JoinAsync(_mia, _bas, group.Id, _basId, Token);

        var response = await _bas.PutAsJsonAsync(GroupPaths.Group(group.Id), new GroupRequest(" Family "), RSipeJsonContext.Default.GroupRequest, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("Family", (await _mia.GetFromJsonAsync(GroupPaths.Group(group.Id), RSipeJsonContext.Default.GroupSummary, Token))!.Name);
        var empty = await _bas.PutAsJsonAsync(GroupPaths.Group(group.Id), new GroupRequest(" "), RSipeJsonContext.Default.GroupRequest, Token);
        Assert.Equal(HttpStatusCode.BadRequest, empty.StatusCode);
    }

    [Fact]
    public async Task AddMember_TwiceChangesNothing_AndTheInvitedShowsByNameAsNotAccepted()
    {
        var group = await CreateAsync(_mia, "Home");

        var first = await AddAsync(_mia, group.Id, _basId);
        var second = await AddAsync(_mia, group.Id, _basId);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        Assert.Equal(HttpStatusCode.OK, second.StatusCode);
        Assert.Equal(["Bas", "Mia"], await MemberNamesOfAsync(_mia, group.Id));
        Assert.Equal([new GroupMemberName(_basId, "Bas", false), new GroupMemberName(_miaId, "Mia")],
            (await _mia.GetFromJsonAsync(GroupPaths.Group(group.Id), RSipeJsonContext.Default.GroupSummary, Token))!.Members);
        Assert.Equal(2, await _app.WithDatabaseAsync(database => database.GroupMembers.CountAsync(Token)));
        // The group is not on Bas's list until he accepts.
        Assert.Empty(await ListAsync(_bas));
        await GroupKit.AcceptAsync(_bas, group.Id, Token);
        Assert.Equal([group.Id], (await ListAsync(_bas)).Select(row => row.Id));
    }

    [Fact]
    public async Task AddMember_WhoDoesNotExistOrLeft_Returns400WithAMessage()
    {
        var group = await CreateAsync(_mia, "Home");
        await _cleo.DeleteAsync(AccountPaths.Me, Token);

        var left = await AddAsync(_mia, group.Id, _cleoId);
        var unknown = await AddAsync(_mia, group.Id, 9999);

        Assert.Equal(HttpStatusCode.BadRequest, left.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, unknown.StatusCode);
        Assert.Contains("member", await unknown.Content.ReadAsStringAsync(Token), StringComparison.Ordinal);
        Assert.Equal(["Mia"], await MemberNamesOfAsync(_mia, group.Id));
    }

    [Fact]
    public async Task RemoveMember_TakesThemOutOfTheGroup_AndOtherMembersStay()
    {
        var group = await CreateAsync(_mia, "Home");
        await AddAsync(_mia, group.Id, _basId);
        await AddAsync(_mia, group.Id, _cleoId);

        var response = await _mia.DeleteAsync(GroupPaths.Member(group.Id, _basId), Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal(["Cleo", "Mia"], await MemberNamesOfAsync(_mia, group.Id));
        Assert.Empty(await ListAsync(_bas));
        // Removing someone who is not in the group gives the same answer.
        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(GroupPaths.Member(group.Id, _basId), Token)).StatusCode);
    }

    [Fact]
    public async Task Leave_TheLastMemberTakesTheGroupWithThem()
    {
        var group = await CreateAsync(_mia, "Home");
        await GroupKit.JoinAsync(_mia, _bas, group.Id, _basId, Token);

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(GroupPaths.Mine(group.Id), Token)).StatusCode);
        Assert.Equal(["Bas"], await MemberNamesOfAsync(_bas, group.Id));
        Assert.Equal(HttpStatusCode.NotFound, (await _mia.GetAsync(GroupPaths.Group(group.Id), Token)).StatusCode);

        Assert.Equal(HttpStatusCode.NoContent, (await _bas.DeleteAsync(GroupPaths.Mine(group.Id), Token)).StatusCode);
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.Groups.CountAsync(Token)));
        Assert.Equal(0, await _app.WithDatabaseAsync(database => database.GroupMembers.CountAsync(Token)));
    }

    [Fact]
    public async Task Delete_RemovesTheGroupAndItsMembers_ForAnyMember()
    {
        var group = await CreateAsync(_mia, "Home");
        await GroupKit.JoinAsync(_mia, _bas, group.Id, _basId, Token);
        var other = await CreateAsync(_mia, "Other");

        Assert.Equal(HttpStatusCode.NoContent, (await _bas.DeleteAsync(GroupPaths.Group(group.Id), Token)).StatusCode);

        Assert.Equal([other.Id], (await ListAsync(_mia)).Select(row => row.Id));
        Assert.Empty(await ListAsync(_bas));
        Assert.Equal(1, await _app.WithDatabaseAsync(database => database.GroupMembers.CountAsync(Token)));
    }

    [Fact]
    public async Task List_GivesOnlyMyGroups_ByName_WithMembersByName_AndNoEmailAddress()
    {
        var zoo = await CreateAsync(_mia, "Zoo");
        await CreateAsync(_mia, "ägg");
        await CreateAsync(_bas, "Not Mia's");
        await AddAsync(_mia, zoo.Id, _cleoId);

        var response = await _mia.GetAsync(GroupPaths.Groups, Token);
        var body = await response.Content.ReadAsStringAsync(Token);
        var list = await ListAsync(_mia);

        Assert.Equal(["ägg", "Zoo"], list.Select(row => row.Name));
        Assert.Equal(["Cleo", "Mia"], list[1].Members.Select(member => member.Name));
        Assert.DoesNotContain("@", body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task MemberNames_AreEveryActiveMember_WithoutEmailAndWithoutAMemberWhoLeft()
    {
        await _cleo.DeleteAsync(AccountPaths.Me, Token);

        var response = await _mia.GetAsync(GroupPaths.Members, Token);
        var body = await response.Content.ReadAsStringAsync(Token);
        var names = await _bas.GetFromJsonAsync(GroupPaths.Members, RSipeJsonContext.Default.GroupMemberNameArray, Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.DoesNotContain("@", body, StringComparison.Ordinal);
        Assert.DoesNotContain("Cleo", body, StringComparison.Ordinal);
        Assert.Contains("Mia", names!.Select(name => name.Name));
        Assert.Contains("Bas", names!.Select(name => name.Name));
        Assert.DoesNotContain(names!, name => name.Id == _cleoId);
    }

    [Fact]
    public async Task Create_WhenTheBodyIsNotAGroup_Returns400()
    {
        var response = await _mia.PostAsync(GroupPaths.Groups, JsonContent.Create(new { nope = 1 }), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

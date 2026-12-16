using System.Net.Http.Json;
using System.Text;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Week;
using static RSipe.App.Tests.Support.WeekKit;

namespace RSipe.App.Tests;

// Who reads and sets the shopping days of which plan.
public sealed class ShoppingDaysApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";
    private const string Cleo = "cleo@example.com";
    private const ShoppingDays WedAndSat = ShoppingDays.Wednesday | ShoppingDays.Saturday;

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private HttpClient _cleo = null!;
    private int _basId;
    private int _group;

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
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task APlan_HasNoShoppingDaysUntilTheyAreSet()
    {
        Assert.Equal(new WeekShoppingDays(_group, ShoppingDays.None), await ReadAsync(_mia, _group));
        Assert.Equal(new WeekShoppingDays(null, ShoppingDays.None), await ReadAsync(_mia, null));
    }

    [Fact]
    public async Task GroupDays_AreSharedByTheMembers_AndTheOnlyMeDaysAreApart()
    {
        Assert.Equal(HttpStatusCode.NoContent, (await SetAsync(_bas, _group, WedAndSat)).StatusCode);
        Assert.Equal(HttpStatusCode.NoContent, (await SetAsync(_bas, null, ShoppingDays.Friday)).StatusCode);

        Assert.Equal(WedAndSat, (await ReadAsync(_mia, _group)).Days);
        Assert.Equal(ShoppingDays.None, (await ReadAsync(_mia, null)).Days);
        Assert.Equal(ShoppingDays.Friday, (await ReadAsync(_bas, null)).Days);
    }

    [Fact]
    public async Task AnOutsiderAndAnInvitedPerson_GetNotFound_AndNothingChanges()
    {
        await SetAsync(_mia, _group, WedAndSat);
        await GroupKit.InviteAsync(_mia, _group, await _app.AddMemberAsync("Dan", "dan@example.com"), Token);
        var dan = _app.ClientWithSession(await _app.SignInAsync("dan@example.com"));

        foreach (var client in new[] { _cleo, dan })
        {
            Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync(WeekPaths.ShoppingDaysOf(_group), Token)).StatusCode);
            Assert.Equal(HttpStatusCode.NotFound, (await SetAsync(client, _group, ShoppingDays.Monday)).StatusCode);
        }

        Assert.Equal(WedAndSat, (await ReadAsync(_mia, _group)).Days);
    }

    [Theory]
    [InlineData("""{"groupId":null,"days":128}""")]
    [InlineData("""{"groupId":null,"days":-1}""")]
    [InlineData("""{"groupId":null,"days":"Someday"}""")]
    [InlineData("[]")]
    public async Task ABodyThatIsNoSetOfWeekdays_IsRefused(string body)
    {
        using var content = new StringContent(body, Encoding.UTF8, "application/json");

        Assert.Equal(HttpStatusCode.BadRequest, (await _mia.PutAsync(WeekPaths.ShoppingDays, content, Token)).StatusCode);
        Assert.Equal(ShoppingDays.None, (await ReadAsync(_mia, null)).Days);
    }

    [Fact]
    public async Task WithoutASignIn_BothCallsAreRefused()
    {
        var anonymous = _app.CreateClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(WeekPaths.ShoppingDaysOf(null), Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await SetAsync(anonymous, null, WedAndSat)).StatusCode);
    }

    [Fact]
    public async Task LeavingTheApp_ClearsTheMembersOwnDays_AndKeepsTheGroups()
    {
        await SetAsync(_bas, null, WedAndSat);
        await SetAsync(_bas, _group, ShoppingDays.Friday);

        Assert.Equal(HttpStatusCode.NoContent, (await _bas.DeleteAsync(AccountPaths.Me, Token)).StatusCode);

        Assert.Equal(ShoppingDays.None, await _app.WithDatabaseAsync(database => database.Users.Where(user => user.Id == _basId).Select(user => user.ShoppingDays).SingleAsync(Token)));
        Assert.Equal(ShoppingDays.Friday, (await ReadAsync(_mia, _group)).Days);
    }

    private static async Task<WeekShoppingDays> ReadAsync(HttpClient client, int? group) =>
        (await client.GetFromJsonAsync(WeekPaths.ShoppingDaysOf(group), RSipeJsonContext.Default.WeekShoppingDays, Token))!;

    private static Task<HttpResponseMessage> SetAsync(HttpClient client, int? group, ShoppingDays days) =>
        client.PutAsJsonAsync(WeekPaths.ShoppingDays, new WeekShoppingDays(group, days), RSipeJsonContext.Default.WeekShoppingDays, Token);
}

using Microsoft.EntityFrameworkCore;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Push;
using static RSipe.App.Tests.Support.PushKit;

namespace RSipe.App.Tests;

// The Web Push API at /api/v1/push: the server's key, and a device's subscription, which ends with its session.
// See docs/features/freezer-reminders.md.
public sealed class PushApiTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _mia = null!;
    private int _codeMails;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
        _mia = await SessionAsync();
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    // Another device of Mia: a session of its own.
    private async Task<HttpClient> SessionAsync()
    {
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        return _app.ClientWithSession(await _app.SignInAsync(Mia, ++_codeMails));
    }

    private Task<List<PushSubscription>> RowsAsync() =>
        _app.WithDatabaseAsync(database => database.PushSubscriptions.AsNoTracking().OrderBy(row => row.Id).ToListAsync(Token));

    private static async Task<string> KeyAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(PushPaths.Key, RSipeJsonContext.Default.PushKeyAnswer, Token))!.PublicKey;

    [Fact]
    public async Task Key_IsMadeAtTheFirstCall_AndStaysTheSame()
    {
        var first = await KeyAsync(_mia);
        var second = await KeyAsync(await SessionAsync());

        Assert.Equal("public-1", first);
        Assert.Equal(first, second);
        Assert.Equal(1, await _app.WithDatabaseAsync(database => database.PushKeys.CountAsync(Token)));
    }

    [Fact]
    public async Task EveryCall_WithoutASession_Returns401()
    {
        var anonymous = _app.NewClient();

        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.GetAsync(PushPaths.Key, Token)).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.PutSubscriptionAsync(Subscription())).StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, (await anonymous.DeleteAsync(PushPaths.Subscription, Token)).StatusCode);
    }

    [Fact]
    public async Task Put_KeepsOneSubscriptionPerDevice()
    {
        await _mia.SubscribeAsync();
        await _mia.SubscribeAsync(Subscription(minutes: 18 * 60 + 15, language: "nl"));

        var row = Assert.Single(await RowsAsync());
        Assert.Equal((Endpoint, 18 * 60 + 15, "nl"), (row.Endpoint, row.Minutes, row.Language));
    }

    [Fact]
    public async Task Put_TheSameAddressFromANewSession_MovesIt_AndKeepsTheDayOfTheLastCheck()
    {
        await _mia.SubscribeAsync();
        var day = new DateOnly(2026, 12, 8);
        await _app.WithDatabaseAsync(database => database.PushSubscriptions.ExecuteUpdateAsync(set => set.SetProperty(row => row.CheckedOn, day), Token));
        var before = Assert.Single(await RowsAsync());

        await (await SessionAsync()).SubscribeAsync();

        var after = Assert.Single(await RowsAsync());
        Assert.NotEqual(before.SessionId, after.SessionId);
        Assert.Equal(day, after.CheckedOn);
    }

    [Theory]
    [InlineData("https://example.com/push", 1200, "en")]
    [InlineData(Endpoint, 1201, "en")]
    [InlineData(Endpoint, 1200, "de")]
    public async Task Put_ABrokenField_Returns400_AndStoresNothing(string endpoint, int minutes, string language)
    {
        var response = await _mia.PutSubscriptionAsync(Subscription(endpoint, minutes, language));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await RowsAsync());
    }

    [Fact]
    public async Task Put_OnlyInvitations_StoresNoReminderTime_ThatNoReleaseFindsDue()
    {
        await _mia.SubscribeAsync(InviteSubscription());

        var row = Assert.Single(await RowsAsync());
        Assert.Equal((PushRules.NoReminder, true), (row.Minutes, row.Invites));
        // A reminder is due when its minute is at or before the minute of the day, which is at most 23:59.
        Assert.True(row.Minutes > 23 * 60 + 59);
    }

    [Fact]
    public async Task Put_TheTwoPurposesAreSavedApart_AndTheOtherOneStays()
    {
        await _mia.SubscribeAsync();
        var reminder = Assert.Single(await RowsAsync());
        Assert.Equal((PushRules.DefaultMinutes, false), (reminder.Minutes, reminder.Invites));

        await _mia.SubscribeAsync(Subscription(invites: true));
        var both = Assert.Single(await RowsAsync());
        Assert.Equal((PushRules.DefaultMinutes, true), (both.Minutes, both.Invites));

        await _mia.SubscribeAsync(InviteSubscription());
        var invitesOnly = Assert.Single(await RowsAsync());
        Assert.Equal((PushRules.NoReminder, true), (invitesOnly.Minutes, invitesOnly.Invites));
    }

    [Fact]
    public async Task Put_JoinRequests_IsSavedApartFromTheOtherTwo()
    {
        await _mia.SubscribeAsync(Subscription(minutes: null, joinRequests: true));
        var only = Assert.Single(await RowsAsync());
        Assert.Equal((PushRules.NoReminder, false, true), (only.Minutes, only.Invites, only.JoinRequests));

        await _mia.SubscribeAsync(Subscription(invites: true, joinRequests: true));
        var all = Assert.Single(await RowsAsync());
        Assert.Equal((PushRules.DefaultMinutes, true, true), (all.Minutes, all.Invites, all.JoinRequests));

        await _mia.SubscribeAsync(InviteSubscription());
        var off = Assert.Single(await RowsAsync());
        Assert.False(off.JoinRequests);
    }

    [Fact]
    public async Task Put_WithNeitherPurpose_Returns400_AndStoresNothing()
    {
        var response = await _mia.PutSubscriptionAsync(Subscription(minutes: null, invites: false));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await RowsAsync());
    }

    [Fact]
    public async Task Put_WithTheDevelopmentSignIn_Returns400_ForItHasNoSession()
    {
        var response = await _app.CreateClientFor("Test cook").PutSubscriptionAsync(Subscription());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(await RowsAsync());
    }

    [Fact]
    public async Task Delete_RemovesOnlyThisDevicesSubscription()
    {
        var other = await SessionAsync();
        await _mia.SubscribeAsync();
        await other.SubscribeAsync(Subscription(Endpoint + "-other"));

        Assert.Equal(HttpStatusCode.NoContent, (await _mia.DeleteAsync(PushPaths.Subscription, Token)).StatusCode);

        Assert.Equal(Endpoint + "-other", Assert.Single(await RowsAsync()).Endpoint);
    }

    [Fact]
    public async Task SignOut_RemovesTheSubscriptionOfThatDevice()
    {
        var other = await SessionAsync();
        await _mia.SubscribeAsync();
        await other.SubscribeAsync(Subscription(Endpoint + "-other"));

        await _mia.PostAsync(AccountPaths.SignOut, content: null, Token);

        Assert.Equal(Endpoint + "-other", Assert.Single(await RowsAsync()).Endpoint);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task SignOutEverywhere_AndLeaving_RemoveEverySubscription(bool leaves)
    {
        var other = await SessionAsync();
        await _mia.SubscribeAsync();
        await other.SubscribeAsync(Subscription(Endpoint + "-other"));

        var response = leaves
            ? await _mia.DeleteAsync(AccountPaths.Me, Token)
            : await _mia.PostAsync(AccountPaths.SignOutEverywhere, content: null, Token);

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
        Assert.Empty(await RowsAsync());
    }

    [Fact]
    public async Task TheLogs_NeverHoldTheAddress()
    {
        await _mia.SubscribeAsync();
        await _mia.PutSubscriptionAsync(Subscription("https://example.com/secret-address"));

        Assert.DoesNotContain(_app.Logs.Lines, line => line.Contains("synthetic-device") || line.Contains("secret-address"));
    }
}

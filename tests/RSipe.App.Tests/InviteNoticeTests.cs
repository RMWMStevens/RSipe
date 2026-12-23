using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Push;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Groups;
using RSipe.Lib.Push;
using static RSipe.App.Tests.Support.GroupKit;
using static RSipe.App.Tests.Support.PushKit;

namespace RSipe.App.Tests;

// The push that goes to a member's devices when someone invites them to a group, and the invitation count on /api/v1/me.
// The notice is sent in the background, after the "add" answer, so a test waits for the pushes it expects. A test that
// expects no push for an invitation makes a second invitation that does send, and waits for that one: the queue
// handles invitations in order, so the earlier one is done by then. See docs/features/group-invitation-notices.md.
public sealed class InviteNoticeTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Bas = "bas@example.com";
    private const string Cleo = "cleo@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private readonly Dictionary<string, int> _mails = [];
    private HttpClient _mia = null!;
    private HttpClient _bas = null!;
    private HttpClient _cleo = null!;
    private int _miaId;
    private int _basId;
    private int _cleoId;
    private int _group;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _miaId = await _app.AddMemberAsync("Mia", Mia);
        _basId = await _app.AddMemberAsync("Bas", Bas);
        _cleoId = await _app.AddMemberAsync("Cleo", Cleo);
        _mia = await SessionAsync(Mia);
        _bas = await SessionAsync(Bas);
        _cleo = await SessionAsync(Cleo);
        _group = await CreateGroupAsync(_mia, "Home");
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    // One device of a member: a session of its own.
    private async Task<HttpClient> SessionAsync(string email)
    {
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        _mails[email] = _mails.GetValueOrDefault(email) + 1;
        return _app.ClientWithSession(await _app.SignInAsync(email, _mails[email]));
    }

    private static async Task<int> CreateGroupAsync(HttpClient client, string name)
    {
        var response = await client.PostAsJsonAsync(GroupPaths.Groups, new GroupRequest(name), RSipeJsonContext.Default.GroupRequest, Token);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.GroupSummary, Token))!.Id;
    }

    private async Task WaitForPushesAsync(int count)
    {
        var limit = TimeSpan.FromSeconds(10);
        var start = DateTime.UtcNow;
        while (_app.Push.Sent.Count < count)
        {
            if (DateTime.UtcNow - start > limit)
            {
                throw new TimeoutException($"Expected {count} pushes within {limit.TotalSeconds} s, got {_app.Push.Sent.Count}.");
            }

            await Task.Delay(20, Token);
        }
    }

    // Invites Cleo, who has a device with invitation notices, and waits for her push: the pushes before it are done.
    private async Task<SentPush[]> SentThroughACleoInviteAsync(string cleoEndpoint)
    {
        var before = _app.Push.Sent.Count;
        Assert.Equal(HttpStatusCode.OK, (await InviteAsync(_mia, _group, _cleoId, Token)).StatusCode);
        await WaitForPushesAsync(before + 1);
        var sent = _app.Push.Sent.Snapshot();
        Assert.Equal(cleoEndpoint, sent[^1].Target.Endpoint);
        return sent;
    }

    private async Task<Me> MeAsync(HttpClient client) =>
        (await client.GetFromJsonAsync(AccountPaths.Me, RSipeJsonContext.Default.Me, Token))!;

    [Fact]
    public async Task Invite_SendsOnePushToEachDeviceWithInvitationNotices_AndNoOther()
    {
        var phone = _bas;
        var tablet = await SessionAsync(Bas);
        var reminderOnly = await SessionAsync(Bas);
        await phone.SubscribeAsync(InviteSubscription(Endpoint + "-phone"));
        await tablet.SubscribeAsync(Subscription(Endpoint + "-tablet", language: "nl", invites: true));
        await reminderOnly.SubscribeAsync(Subscription(Endpoint + "-reminder"));
        await _cleo.SubscribeAsync(InviteSubscription(Endpoint + "-cleo"));

        Assert.Equal(HttpStatusCode.OK, (await InviteAsync(_mia, _group, _basId, Token)).StatusCode);
        await WaitForPushesAsync(2);
        var sent = await SentThroughACleoInviteAsync(Endpoint + "-cleo");

        Assert.Equal(
            new[] { Endpoint + "-phone", Endpoint + "-tablet", Endpoint + "-cleo" }.Order(),
            sent.Select(push => push.Target.Endpoint).Order());
        var english = sent.Single(push => push.Target.Endpoint == Endpoint + "-phone");
        Assert.Equal(("You are invited to Home", "With Mia.", InviteNoticeOrchestrator.TimeToLive), (english.Title, english.Body, english.TimeToLive));
        var dutch = sent.Single(push => push.Target.Endpoint == Endpoint + "-tablet");
        Assert.Equal(("Je bent uitgenodigd voor Home", "Met Mia."), (dutch.Title, dutch.Body));
    }

    [Fact]
    public async Task Push_CarriesTheGroupAndTheWordsOfTheButtonsAndTheOutcome_InTheLanguageOfTheDevice()
    {
        await _bas.SubscribeAsync(Subscription(language: "nl", minutes: null, invites: true));

        await InviteAsync(_mia, _group, _basId, Token);
        await WaitForPushesAsync(1);

        using var message = JsonDocument.Parse(_app.Push.Sent.Snapshot().Single().Json);
        var root = message.RootElement;
        var invite = root.GetProperty("invite");
        Assert.Equal($"rsipe-invite-{_group}", root.GetProperty("tag").GetString());
        Assert.Equal(_group, invite.GetProperty("groupId").GetInt32());
        string[] words = [.. new[] { "accept", "decline", "accepted", "declined" }.Select(name => invite.GetProperty(name).GetString()!)];
        Assert.Equal(["Accepteren", "Weigeren", "Je zit nu in Home.", "Uitnodiging afgewezen."], words);
        Assert.False(string.IsNullOrEmpty(invite.GetProperty("failed").GetString()));
    }

    [Fact]
    public async Task Push_HoldsOnlyTheGroupNameAndTheNamesOfThePeopleWhoAccepted()
    {
        // Cleo accepted, and Dirk is invited too: his name is not shown to Bas.
        await JoinAsync(_mia, _cleo, _group, _cleoId, Token);
        var dirk = await _app.AddMemberAsync("Dirk", "dirk@example.com");
        await InviteAsync(_mia, _group, dirk, Token);
        await _bas.SubscribeAsync(InviteSubscription());

        await InviteAsync(_mia, _group, _basId, Token);
        await WaitForPushesAsync(1);

        var push = _app.Push.Sent.Snapshot().Single();
        Assert.Equal("With Cleo and Mia.", push.Body);
        Assert.DoesNotContain("Dirk", push.Json);
        Assert.DoesNotContain("Bas", push.Json);
    }

    [Fact]
    public async Task Invite_ThatNothingMade_SendsNoPush()
    {
        await _bas.SubscribeAsync(InviteSubscription(Endpoint + "-bas"));
        await _cleo.SubscribeAsync(InviteSubscription(Endpoint + "-cleo"));
        await InviteAsync(_mia, _group, _basId, Token);
        await WaitForPushesAsync(1);

        // The same person again, a member of the group already, and a person who does not exist.
        await InviteAsync(_mia, _group, _basId, Token);
        await InviteAsync(_mia, _group, _miaId, Token);
        Assert.Equal(HttpStatusCode.BadRequest, (await InviteAsync(_mia, _group, 9999, Token)).StatusCode);
        var sent = await SentThroughACleoInviteAsync(Endpoint + "-cleo");

        Assert.Equal([Endpoint + "-bas", Endpoint + "-cleo"], sent.Select(push => push.Target.Endpoint));
    }

    [Fact]
    public async Task Invite_TakenBackAndMadeAgain_SendsOnePushADay_AndTheInvitationStillShows()
    {
        await _bas.SubscribeAsync(InviteSubscription(Endpoint + "-bas"));
        await _cleo.SubscribeAsync(InviteSubscription(Endpoint + "-cleo"));
        await InviteAsync(_mia, _group, _basId, Token);
        await WaitForPushesAsync(1);

        await _mia.DeleteAsync(new Uri(GroupPaths.Member(_group, _basId), UriKind.Relative), Token);
        await InviteAsync(_mia, _group, _basId, Token);
        var sent = await SentThroughACleoInviteAsync(Endpoint + "-cleo");

        Assert.Equal([Endpoint + "-bas", Endpoint + "-cleo"], sent.Select(push => push.Target.Endpoint));
        Assert.Single((await _bas.GetFromJsonAsync(GroupPaths.Invitations, RSipeJsonContext.Default.GroupInvitationArray, Token))!);

        _app.Clock.Advance(TimeSpan.FromDays(1));
        await _mia.DeleteAsync(new Uri(GroupPaths.Member(_group, _basId), UriKind.Relative), Token);
        await InviteAsync(_mia, _group, _basId, Token);
        await WaitForPushesAsync(3);
    }

    [Fact]
    public async Task Invite_ForAMemberWhoLeft_IsRefused_AndSendsNoPush()
    {
        await _bas.SubscribeAsync(InviteSubscription(Endpoint + "-bas"));
        await _cleo.SubscribeAsync(InviteSubscription(Endpoint + "-cleo"));
        Assert.Equal(HttpStatusCode.NoContent, (await _bas.DeleteAsync(AccountPaths.Me, Token)).StatusCode);

        Assert.Equal(HttpStatusCode.BadRequest, (await InviteAsync(_mia, _group, _basId, Token)).StatusCode);
        var sent = await SentThroughACleoInviteAsync(Endpoint + "-cleo");

        Assert.Single(sent);
    }

    [Fact]
    public async Task Invite_ForADeviceWhoseSessionEnded_SendsNoPush()
    {
        var other = await SessionAsync(Bas);
        await _bas.SubscribeAsync(InviteSubscription(Endpoint + "-signed-out"));
        await other.SubscribeAsync(InviteSubscription(Endpoint + "-open"));
        await _cleo.SubscribeAsync(InviteSubscription(Endpoint + "-cleo"));
        await _bas.PostAsync(AccountPaths.SignOut, content: null, Token);

        await InviteAsync(_mia, _group, _basId, Token);
        await WaitForPushesAsync(1);
        var sent = await SentThroughACleoInviteAsync(Endpoint + "-cleo");

        Assert.Equal([Endpoint + "-open", Endpoint + "-cleo"], sent.Select(push => push.Target.Endpoint));
    }

    [Fact]
    public async Task Invite_ForADeviceThatWasNotUsedForTheWholeSessionLifetime_SendsNoPush()
    {
        await _bas.SubscribeAsync(InviteSubscription(Endpoint + "-old"));
        _app.Clock.Advance(RSipe.App.Login.Sessions.Lifetime + TimeSpan.FromDays(1));
        // Cleo and Mia open the app now, so their sessions are alive; Bas' session is of age.
        await _app.WithDatabaseAsync(database => database.Sessions.Where(session => session.UserId != _basId)
            .ExecuteUpdateAsync(set => set.SetProperty(session => session.LastUsedAt, _app.Clock.GetUtcNow().UtcDateTime), Token));
        await _cleo.SubscribeAsync(InviteSubscription(Endpoint + "-cleo"));

        await InviteAsync(_mia, _group, _basId, Token);
        var sent = await SentThroughACleoInviteAsync(Endpoint + "-cleo");

        Assert.Single(sent);
    }

    [Fact]
    public async Task Invite_ForADeviceWhoseSessionStartedAYearAgo_SendsNoPush()
    {
        await _bas.SubscribeAsync(InviteSubscription(Endpoint + "-old"));
        var started = _app.Clock.GetUtcNow().UtcDateTime - RSipe.App.Login.Sessions.MaxAge;
        await _app.WithDatabaseAsync(database => database.Sessions.Where(session => session.UserId == _basId)
            .ExecuteUpdateAsync(set => set.SetProperty(session => session.CreatedAt, started), Token));
        await _cleo.SubscribeAsync(InviteSubscription(Endpoint + "-cleo"));

        await InviteAsync(_mia, _group, _basId, Token);
        var sent = await SentThroughACleoInviteAsync(Endpoint + "-cleo");

        Assert.Single(sent);
    }

    [Fact]
    public async Task Invite_AnswersBeforeThePushIsSent()
    {
        await _bas.SubscribeAsync(InviteSubscription());
        var hold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _app.Push.Hold = hold;

        var answer = await InviteAsync(_mia, _group, _basId, Token);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        Assert.Empty(_app.Push.Sent.Snapshot());
        hold.SetResult();
        await WaitForPushesAsync(1);
    }

    [Fact]
    public async Task Invite_OneDeviceThatFails_DoesNotStopTheOthers()
    {
        await _bas.SubscribeAsync(InviteSubscription(Endpoint + "-bas"));
        var tablet = await SessionAsync(Bas);
        await tablet.SubscribeAsync(InviteSubscription(Endpoint + "-tablet"));
        _app.Push.ThrowsFor = Endpoint + "-bas";

        var answer = await InviteAsync(_mia, _group, _basId, Token);

        Assert.Equal(HttpStatusCode.OK, answer.StatusCode);
        await WaitForPushesAsync(1);
        Assert.Equal(Endpoint + "-tablet", Assert.Single(_app.Push.Sent.Snapshot()).Target.Endpoint);
        Assert.Contains(_app.Logs.Lines, line => line.Contains($"Invitation notice for group {_group}") && line.Contains("failed"));
    }

    [Fact]
    public async Task Push_ToASubscriptionThePushServiceDropped_DeletesIt()
    {
        await _bas.SubscribeAsync(InviteSubscription());
        _app.Push.Outcome = PushOutcome.Gone;

        await InviteAsync(_mia, _group, _basId, Token);
        await WaitForPushesAsync(1);

        await WaitForAsync(async () => await _app.WithDatabaseAsync(database => database.PushSubscriptions.CountAsync(Token)) == 0);
    }

    private static async Task WaitForAsync(Func<Task<bool>> done)
    {
        var start = DateTime.UtcNow;
        while (!await done())
        {
            Assert.True(DateTime.UtcNow - start < TimeSpan.FromSeconds(10), "The condition did not hold within 10 s.");
            await Task.Delay(20, Token);
        }
    }

    [Fact]
    public async Task Me_CountsTheInvitationsThatWait_AndAnswersDropThem()
    {
        Assert.Equal(0, (await MeAsync(_bas)).Invitations);
        var second = await CreateGroupAsync(_cleo, "Work");

        await InviteAsync(_mia, _group, _basId, Token);
        await InviteAsync(_cleo, second, _basId, Token);
        Assert.Equal(2, (await MeAsync(_bas)).Invitations);

        await AcceptAsync(_bas, _group, Token);
        Assert.Equal(1, (await MeAsync(_bas)).Invitations);

        Assert.Equal(HttpStatusCode.NoContent, (await _bas.DeleteAsync(GroupPaths.Mine(second), Token)).StatusCode);
        Assert.Equal(0, (await MeAsync(_bas)).Invitations);
        // The inviter's own count stays 0.
        Assert.Equal(0, (await MeAsync(_mia)).Invitations);
    }

    [Fact]
    public async Task SignIn_AnswersWithTheInvitationsThatWait()
    {
        await InviteAsync(_mia, _group, _basId, Token);
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        var code = await _app.AskAndReadCodeAsync(Bas, _mails[Bas] + 1);

        var response = await _app.NewClient().VerifyAsync(Bas, code);

        Assert.Equal(1, (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.Me, Token))!.Invitations);
    }
}

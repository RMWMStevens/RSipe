using System.Net.Http.Json;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Groups;

namespace RSipe.App.Tests;

// The waiting group invitations on the client: the count that comes with the account's answer, and the list that is
// asked only while the count is above 0 (docs/features/group-invitation-notices.md, docs/fast-start.md).
public sealed class InvitationStoreTests
{
    private static readonly GroupInvitation Home = new(3, "Home", ["Anna", "Ben"]);

    private readonly FakeStorage _storage = new();
    private readonly Api _api = new();
    private readonly AccountStore _account;
    private readonly InvitationStore _store;
    private int _changed;

    public InvitationStoreTests()
    {
        _account = RecipeKit.Account(_storage);
        _store = Store(_account);
        _store.Changed += () => _changed++;
    }

    private InvitationStore Store(AccountStore account)
    {
        var http = new HttpClient(_api) { BaseAddress = new Uri("http://localhost") };
        return new InvitationStore(account, new GroupApi(http, NullLogger<GroupApi>.Instance, RecipeKit.Status(), RecipeKit.Kept()), _storage);
    }

    private void SignIn(int invitations) => _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member, invitations));

    [Fact]
    public async Task LoadAsync_NobodySignedIn_HasNoInvitations_AndAsksNothing()
    {
        await _store.LoadAsync();

        Assert.Equal(0, _store.Count);
        Assert.Equal(0, _api.Calls);
    }

    [Fact]
    public async Task LoadAsync_NoInvitations_SendsNoRequest()
    {
        SignIn(0);

        await _store.LoadAsync();

        Assert.Equal(0, _store.Count);
        Assert.Equal(0, _api.Calls);
        Assert.Null(_store.List);
    }

    [Fact]
    public async Task LoadAsync_CountFromTheAccount_AsksForTheListOnce()
    {
        SignIn(1);
        Assert.Equal(1, _store.Count);
        Assert.Equal(0, _api.Calls);
        _api.Invitations = [Home];

        await _store.LoadAsync();
        await _store.LoadAsync();

        Assert.Equal(1, _api.Calls);
        Assert.Equal(["Home"], _store.List!.Select(invitation => invitation.Name));
        Assert.False(_store.LoadFailed);
    }

    [Fact]
    public async Task Set_AfterAnAnswerOnTheGroupsPage_MovesTheCountWithoutARequest()
    {
        SignIn(2);
        var changed = _changed;

        _store.Set([Home]);
        Assert.Equal(1, _store.Count);
        Assert.Equal("1", _storage.Get("rsipe.invitations"));

        _store.Set([]);
        Assert.Equal(0, _store.Count);
        Assert.Equal("", _storage.Get("rsipe.invitations"));
        Assert.Equal(0, _api.Calls);
        Assert.Equal(changed + 2, _changed);
    }

    [Fact]
    public async Task LoadAsync_AfterAFreshAnswerOfTheAccount_AsksAgain()
    {
        SignIn(1);
        _api.Invitations = [Home];
        await _store.LoadAsync();

        SignIn(2);
        Assert.Equal(2, _store.Count);
        Assert.Null(_store.List);
        _api.Invitations = [Home, new GroupInvitation(4, "Work", ["Cleo"])];
        await _store.LoadAsync();

        Assert.Equal(2, _api.Calls);
        Assert.Equal(2, _store.List!.Length);
    }

    [Fact]
    public async Task Count_AfterASignOut_IsForgotten()
    {
        SignIn(1);
        _api.Invitations = [Home];
        await _store.LoadAsync();

        await _account.SignedOutAsync();

        Assert.Equal(0, _store.Count);
        Assert.Null(_store.List);
    }

    [Fact]
    public async Task Count_IsKeptOnTheDevice_UntilASignOut()
    {
        SignIn(2);
        Assert.Equal("2", _storage.Get("rsipe.invitations"));

        await _account.SignedOutAsync();

        Assert.True(string.IsNullOrEmpty(_storage.Get("rsipe.invitations")));
    }

    [Fact]
    public async Task Count_BeforeTheAccountsAnswer_IsTheKeptCount_AndAsksNothing()
    {
        SignIn(2);
        // The next start: the member and the count come from the device, before /api/v1/me answers.
        var account = RecipeKit.Account(_storage);
        account.ReadCache();
        var store = Store(account);

        await store.LoadAsync();

        Assert.Equal((2, 0), (store.Count, _api.Calls));
    }

    [Fact]
    public async Task LoadAsync_AfterAFailedAsk_KeepsTheCount_AndAsksAgainOnlyAfterAFreshAnswer()
    {
        SignIn(1);
        _api.Status = HttpStatusCode.ServiceUnavailable;

        await _store.LoadAsync();
        await _store.LoadAsync();

        Assert.Equal((1, 1, true), (_store.Count, _api.Calls, _store.LoadFailed));
        Assert.Null(_store.List);

        _api.Status = HttpStatusCode.OK;
        _api.Invitations = [Home];
        SignIn(1);
        await _store.LoadAsync();

        Assert.Equal(["Home"], _store.List!.Select(invitation => invitation.Name));
        Assert.False(_store.LoadFailed);
    }

    [Fact]
    public async Task LoadAsync_A401_EndsTheSession()
    {
        SignIn(1);
        _api.Status = HttpStatusCode.Unauthorized;

        await _store.LoadAsync();

        Assert.False(_account.IsSignedIn);
        Assert.Equal(0, _store.Count);
    }

    [Fact]
    public async Task LoadAsync_AnAnswerAfterSet_IsDropped()
    {
        SignIn(1);
        var gate = new TaskCompletionSource();
        _api.Gate = gate.Task;
        _api.Invitations = [Home];

        var asking = _store.LoadAsync();
        _store.Set([]);
        gate.SetResult();
        await asking;

        Assert.Equal(0, _store.Count);
        Assert.Empty(_store.List!);
    }

    [Fact]
    public async Task LoadAsync_AFreshAnswerOfTheAccountDuringTheAsk_RaisesChanged_SoTheNextRenderAsksAgain()
    {
        SignIn(1);
        var gate = new TaskCompletionSource();
        _api.Gate = gate.Task;
        _api.Invitations = [Home];

        var asking = _store.LoadAsync();
        SignIn(1);
        var before = _changed;
        gate.SetResult();
        await asking;

        // The late answer is dropped, but the change makes the component render and ask again.
        Assert.Equal(before + 1, _changed);
        Assert.Null(_store.List);
        await _store.LoadAsync();
        Assert.Equal(2, _api.Calls);
        Assert.Equal("Home", Assert.Single(_store.List!).Name);
    }

    private sealed class Api : HttpMessageHandler
    {
        public GroupInvitation[] Invitations { get; set; } = [];

        public HttpStatusCode Status { get; set; } = HttpStatusCode.OK;

        public Task? Gate { get; set; }

        public int Calls { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            Assert.Equal(GroupPaths.Invitations, request.RequestUri!.AbsolutePath);
            if (Gate is { } gate)
            {
                await gate;
            }

            return Status == HttpStatusCode.OK
                ? new HttpResponseMessage(Status) { Content = JsonContent.Create(Invitations, RSipeJsonContext.Default.GroupInvitationArray) }
                : new HttpResponseMessage(Status);
        }
    }
}

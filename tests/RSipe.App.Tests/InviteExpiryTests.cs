using System.Net.Http.Json;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Login;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;

namespace RSipe.App.Tests;

/// <summary>An invite works for 30 days after its last mail.</summary>
public sealed class InviteExpiryTests : IAsyncLifetime
{
    private const string Ans = "ans@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };
    private HttpClient _admin = null!;

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        _admin = _app.ClientWithSession(await _app.SignInAsync(AppFactory.AdminEmail));
        var invited = await _admin.PostAsync(
            AccountPaths.Invites, JsonContent.Create(new InviteRequest("Ans", Ans, MailLanguage.En), RSipeJsonContext.Default.InviteRequest), Token);
        Assert.Equal(HttpStatusCode.Created, invited.StatusCode);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    private async Task<InviteSummary> ListedInviteAsync() =>
        Assert.Single((await _admin.GetFromJsonAsync(AccountPaths.People, RSipeJsonContext.Default.PeopleList, Token))!.Invites);

    // Asks for a code for the invited address and returns once the background runner is done with it.
    private async Task AskCodeAsync()
    {
        Assert.Equal(HttpStatusCode.Accepted, (await _app.NewClient().AskCodeAsync(Ans)).StatusCode);
        var done = new TaskCompletionSource();
        _app.Services.GetRequiredService<BackgroundWork>().Enqueue((_, _) =>
        {
            done.SetResult();
            return Task.CompletedTask;
        });
        await done.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
    }

    private int MailsToAns() => _app.Mail.Sent.Count(mail => mail.To == Ans);

    [Fact]
    public async Task Invite_AfterThirtyDays_IsExpired_AndGetsNoCode_UntilItIsSentAgain()
    {
        _app.Clock.Advance(TimeSpan.FromDays(30) - TimeSpan.FromSeconds(1));
        Assert.False((await ListedInviteAsync()).Expired);

        _app.Clock.Advance(TimeSpan.FromSeconds(1));
        var invite = await ListedInviteAsync();
        Assert.True(invite.Expired);
        await AskCodeAsync();
        Assert.Equal(1, MailsToAns());

        Assert.Equal(HttpStatusCode.OK, (await _admin.PostAsync(AccountPaths.SendInvite(invite.Id), content: null, Token)).StatusCode);
        Assert.False((await ListedInviteAsync()).Expired);
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        await AskCodeAsync();
        // The invite again, then the code.
        Assert.Equal(3, MailsToAns());
    }

    [Fact]
    public async Task Verify_ACodeFromBeforeTheInviteExpired_MakesNoMember()
    {
        _app.Clock.Advance(TimeSpan.FromDays(30) - TimeSpan.FromMinutes(5));
        var code = await _app.AskAndReadCodeAsync(Ans, mailNumber: 2);
        _app.Clock.Advance(TimeSpan.FromMinutes(6));

        var response = await _app.NewClient().VerifyAsync(Ans, code);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}

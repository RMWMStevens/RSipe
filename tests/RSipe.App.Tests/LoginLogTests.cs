using Microsoft.Extensions.DependencyInjection;
using RSipe.App.JoinRequests;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;

namespace RSipe.App.Tests;

// The login logs its events with ids, never an address, a code or a token.
public sealed class LoginLogTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Ans = "ans@example.com";
    private const string Stranger = "stranger@example.com";
    private const string Sam = "sam@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task LoginFlow_LogsEvents_WithoutAddressesCodesOrTokens()
    {
        var secrets = new List<string>();
        var client = _app.NewClient();
        await client.AskCodeAsync(Stranger);
        var code = await _app.AskAndReadCodeAsync(Mia);
        secrets.Add(code);
        var wrong = code == "975318" ? "975319" : "975318";
        secrets.Add(wrong);
        await client.VerifyAsync(Mia, wrong);
        var verified = await client.VerifyAsync(Mia, code);
        var token = LoginKit.SessionTokenIn(verified);
        secrets.Add(token);
        var mia = _app.ClientWithSession(token);
        await mia.PostAsync(AccountPaths.SignOut, content: null, Token);

        var adminToken = await _app.SignInAsync(AppFactory.AdminEmail);
        secrets.Add(adminToken);
        secrets.Add(FakeMailSender.CodeIn(_app.Mail.Sent.Last(mail => mail.To == AppFactory.AdminEmail)));
        var admin = _app.ClientWithSession(adminToken);
        await admin.PostAsync(AccountPaths.Invites, JsonContent.Create(new InviteRequest("Ans", Ans, MailLanguage.En), RSipeJsonContext.Default.InviteRequest), Token);
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        var miaAgain = _app.ClientWithSession(await _app.SignInAsync(Mia, mailNumber: 2));
        await miaAgain.PostAsync(AccountPaths.SignOutEverywhere, content: null, Token);
        _app.Clock.Advance(TimeSpan.FromMinutes(2));
        var miaThird = _app.ClientWithSession(await _app.SignInAsync(Mia, mailNumber: 3));
        await miaThird.DeleteAsync(AccountPaths.Me, Token);
        for (var i = 0; i < SignInRules.MaxTries; i++)
        {
            await client.VerifyAsync(Stranger, $"97000{i}");
        }
        _app.Mail.Fail = true;
        await admin.PostAsync(AccountPaths.Invites, JsonContent.Create(new InviteRequest("Sam", Sam, MailLanguage.En), RSipeJsonContext.Default.InviteRequest), Token);
        var failedRequest = await LoginKit.RequestIdOfAsync(await client.AskCodeAsync(AppFactory.AdminEmail));
        await client.WaitForFailedMailAsync(failedRequest);
        secrets.Add(failedRequest);
        // Requests to join: stored, refused, dropped by the check question, listed by mail (which fails), approved and declined.
        // Mia has left by now, so the name that matches is the admin's.
        _app.Mail.Fail = false;
        foreach (var (name, email, knows, note) in new[]
        {
            ("Zebulon", "zebulon@example.com", "Admin", "Cousin of the aardvark."),
            ("Quirine", "quirine@example.com", "Admin", "Write to spam@example.com"),
            ("Quirine", "quirine@example.com", "Admin", ""),
            ("Wanderer", "wanderer@example.com", "Unknown Person", ""),
        })
        {
            await _app.NewClient().PostAsJsonAsync(AccountPaths.JoinRequests, new JoinRequestRequest(name, email, knows, note, "en"), RSipeJsonContext.Default.JoinRequestRequest, Token);
        }
        _app.Mail.Fail = true;
        // A day later: a list mail waits while 5 mails went out in the last one.
        _app.Clock.Advance(TimeSpan.FromHours(25));
        await _app.Services.GetRequiredService<JoinRequestService>().SweepOnceAsync(Token);
        _app.Mail.Fail = false;
        var requests = (await admin.GetFromJsonAsync(AccountPaths.People, RSipeJsonContext.Default.PeopleList, Token))!.Requests;
        await admin.PostAsync(AccountPaths.ApproveJoinRequest(requests[0].Id), content: null, Token);
        await admin.DeleteAsync(AccountPaths.JoinRequest(requests[1].Id), Token);

        var lines = _app.Logs.Lines;
        string[] events =
        [
            "Sign-in code", "asked", "mailed to user", "no member, open invite or admin", "wrong code", "signed in with code",
            "signed out", "signed out on all devices", "deleted their account", "left:", "Invite", "mailed by user", "joined as admin",
            "locked after", "the mail failed", "Join request refused: the note", "Join request dropped", "join requests failed", "approved by user", "declined by user",
        ];
        foreach (var text in events)
        {
            Assert.Contains(lines, line => line.Contains(text, StringComparison.Ordinal));
        }
        foreach (var secret in secrets.Concat([Mia, Ans, Stranger, Sam, AppFactory.AdminEmail, "mia@", "stranger@", "zebulon", "quirine", "aardvark", "spam@", "wanderer", "Unknown Person"]))
        {
            Assert.DoesNotContain(lines, line => line.Contains(secret, StringComparison.OrdinalIgnoreCase));
        }
    }
}

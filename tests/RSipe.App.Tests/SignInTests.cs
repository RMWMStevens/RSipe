using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Login;
using RSipe.App.Tests.Support;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Text;

namespace RSipe.App.Tests;

// Asking for a code, and the mail that carries it. Signing in with the code is in SignInVerifyTests, and the limits in
// SignInLimitsTests.
public sealed class SignInTests : SignInBase
{
    [Fact]
    public async Task AskCode_MemberAndStranger_GetTheSameAnswer_OnlyTheMemberGetsMail()
    {
        var client = _app.NewClient();

        var stranger = await client.AskCodeAsync(Stranger);
        var member = await client.AskCodeAsync(Mia);

        Assert.Equal(HttpStatusCode.Accepted, stranger.StatusCode);
        Assert.Equal(stranger.StatusCode, member.StatusCode);
        // The bodies differ only in the random request id: the same shape and length.
        var strangerBody = await stranger.Content.ReadAsStringAsync(Token);
        var memberBody = await member.Content.ReadAsStringAsync(Token);
        Assert.Matches(@"^\{""id"":""[A-Za-z0-9_-]{22}""\}$", strangerBody);
        Assert.Matches(@"^\{""id"":""[A-Za-z0-9_-]{22}""\}$", memberBody);
        Assert.NotEqual(strangerBody, memberBody);
        Assert.Equal(HeaderNames(stranger), HeaderNames(member));
        // The runner works in order, so once Mia's mail is there, the stranger's request is done.
        var mail = await _app.Mail.WaitForAsync(Mia);
        Assert.Single(_app.Mail.Sent);
        Assert.DoesNotContain(_app.Mail.Sent, sent => sent.To == Stranger);
        Assert.Matches(@"^\d{6} is your RSipe code$", mail.Subject);
    }

    [Fact]
    public async Task AskCode_MailIsInTheAppsLanguage()
    {
        await _app.NewClient().AskCodeAsync(Mia, MailLanguage.Nl);

        var mail = await _app.Mail.WaitForAsync(Mia);

        Assert.Matches(@"^\d{6} is je RSipe-code$", mail.Subject);
        Assert.StartsWith("Hoi Mia,", mail.Body, StringComparison.Ordinal);
    }

    [Fact]
    public async Task CodeMailFailed_MailToAMemberFails_ReportsFailed_ForThatRequestOnly()
    {
        var client = _app.NewClient();
        _app.Mail.Fail = true;
        var stranger = await LoginKit.RequestIdOfAsync(await client.AskCodeAsync(Stranger));
        var failing = await LoginKit.RequestIdOfAsync(await client.AskCodeAsync(Mia));

        // The runner works in order, so once Mia's failure shows, the stranger's request is done.
        await client.WaitForFailedMailAsync(failing);

        Assert.False(await client.CodeMailFailedAsync(stranger));
    }

    [Fact]
    public async Task CodeMailFailed_MailToTheAdminFails_ReportsFailed()
    {
        var client = _app.NewClient();
        _app.Mail.Fail = true;

        var id = await LoginKit.RequestIdOfAsync(await client.AskCodeAsync(AppFactory.AdminEmail));

        await client.WaitForFailedMailAsync(id);
    }

    [Fact]
    public async Task CodeMailFailed_DaysMailsRunOutInTheBackground_ReportsNotFailed_SoABurstShowsNoMembers()
    {
        // The request-time check lets a request through while a mail is still queued, so the budget
        // can run out before the runner gets to it. This calls the runner's step directly.
        await UseUpTheDaysMailsAsync(TimeSpan.FromHours(1));
        var requestId = RandomName.New();
        using (var scope = _app.Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<SignInOrchestrator>()
                .MailCodeAsync(1, requestId, AppFactory.AdminEmail, "123456", MailLanguage.En, Token);
        }

        var client = _app.NewClient();
        Assert.False(await client.CodeMailFailedAsync(requestId));
        Assert.Empty(_app.Mail.Sent);
    }

    [Fact]
    public async Task CodeMailFailed_MailGoes_StrangerAndUnknownIds_ReportNotFailed()
    {
        var client = _app.NewClient();
        var stranger = await LoginKit.RequestIdOfAsync(await client.AskCodeAsync(Stranger));
        var member = await LoginKit.RequestIdOfAsync(await client.AskCodeAsync(Mia));
        // The runner works in order, so once Mia's mail is there, the stranger's request is done.
        await _app.Mail.WaitForAsync(Mia);

        Assert.False(await client.CodeMailFailedAsync(stranger));
        Assert.False(await client.CodeMailFailedAsync(member));
        Assert.False(await client.CodeMailFailedAsync(RandomName.New()));
        Assert.False(await client.CodeMailFailedAsync(new string('x', 500)));
    }

    [Fact]
    public async Task CodeMailFailed_FailureOlderThanTenMinutes_ReportsNotFailed()
    {
        var client = _app.NewClient();
        _app.Mail.Fail = true;
        var id = await LoginKit.RequestIdOfAsync(await client.AskCodeAsync(Mia));
        await client.WaitForFailedMailAsync(id);

        _app.Clock.Advance(FailedCodeMails.Lifetime + TimeSpan.FromSeconds(1));

        Assert.False(await client.CodeMailFailedAsync(id));
    }

    [Fact]
    public async Task AskCode_WithTheIdOfItsFailedMail_SkipsTheWaitOnce()
    {
        var client = _app.NewClient();
        _app.Mail.Fail = true;
        var failed = await LoginKit.RequestIdOfAsync(await client.AskCodeAsync(Mia));
        await client.WaitForFailedMailAsync(failed);
        _app.Mail.Fail = false;

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.AskCodeAsync(Mia)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await client.AskCodeAsync(Mia, failedRequestId: failed)).StatusCode);
        // The new code has its own wait, which the old id does not skip.
        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.AskCodeAsync(Mia, failedRequestId: failed)).StatusCode);
    }

    [Fact]
    public async Task AskCode_WithTheFailedIdOfAnotherAddress_KeepsTheWait()
    {
        var client = _app.NewClient();
        _app.Mail.Fail = true;
        await client.AskCodeAsync(Stranger);
        var failed = await LoginKit.RequestIdOfAsync(await client.AskCodeAsync(Mia));
        await client.WaitForFailedMailAsync(failed);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.AskCodeAsync(Stranger, failedRequestId: failed)).StatusCode);
    }

    [Fact]
    public async Task AskCode_WithTheIdOfAMailThatWent_KeepsTheWait()
    {
        var client = _app.NewClient();
        var sent = await LoginKit.RequestIdOfAsync(await client.AskCodeAsync(Mia));
        await _app.Mail.WaitForAsync(Mia);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await client.AskCodeAsync(Mia, failedRequestId: sent)).StatusCode);
    }

    [Fact]
    public async Task AskCode_AfterFailedMails_KeepsTheDailyLimitOfTheAddress()
    {
        _app.Mail.Fail = true;
        string? failed = null;
        for (var i = 0; i < SignInOrchestrator.CodesPerDay; i++)
        {
            var client = _app.NewClient();
            failed = await LoginKit.RequestIdOfAsync(await client.AskCodeAsync(Mia, failedRequestId: failed));
            await client.WaitForFailedMailAsync(failed);
        }

        var over = await _app.NewClient().AskCodeAsync(Mia, failedRequestId: failed);

        Assert.Equal(HttpStatusCode.TooManyRequests, over.StatusCode);
        Assert.True(over.Headers.RetryAfter!.Delta > TimeSpan.FromHours(23));
    }

    [Fact]
    public async Task AskCode_CodeIsStoredOnlyAsHashes()
    {
        var code = await _app.AskAndReadCodeAsync(Mia);

        var rows = await _app.WithDatabaseAsync(database => database.SignInCodes.ToListAsync(Token));

        var row = Assert.Single(rows);
        Assert.DoesNotContain(code, row.CodeHash, StringComparison.Ordinal);
        Assert.DoesNotContain("mia", row.EmailHash, StringComparison.Ordinal);
        Assert.Equal(64, row.CodeHash.Length);
    }

    [Theory]
    [InlineData("not-an-address")]
    [InlineData("")]
    public async Task AskCode_NotAnAddress_Returns400(string email)
    {
        var response = await _app.NewClient().AskCodeAsync(email);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(AccountPaths.Code, """{"email":"mia@example.com","language":7}""")]
    [InlineData(AccountPaths.Verify, """{"email":"mia@example.com","code":"123456","language":7}""")]
    public async Task UnknownLanguage_Returns400(string path, string body)
    {
        var response = await _app.NewClient().PostAsync(path, new StringContent(body, System.Text.Encoding.UTF8, "application/json"), Token);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    private static string HeaderNames(HttpResponseMessage response) =>
        string.Join(",", response.Headers.Concat(response.Content.Headers).Select(header => header.Key).Order(StringComparer.Ordinal));
}

using Microsoft.EntityFrameworkCore;
using RSipe.App.Login;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;

namespace RSipe.App.Tests;

// R3 asking for a code, R4 signing in with it, R5 the limits.
public sealed class SignInTests : IAsyncLifetime
{
    private const string Mia = "mia@example.com";
    private const string Stranger = "stranger@example.com";

    private readonly AppFactory _app = new() { LoginEnabled = true };

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public async ValueTask InitializeAsync()
    {
        await _app.MigrateDatabaseAsync(Token);
        await _app.AddMemberAsync("Mia", Mia);
    }

    public async ValueTask DisposeAsync() => await _app.DisposeAsync();

    [Fact]
    public async Task AskCode_MemberAndStranger_GetTheSameAnswer_OnlyTheMemberGetsMail()
    {
        var client = _app.NewClient();

        var stranger = await client.AskCodeAsync(Stranger);
        var member = await client.AskCodeAsync(Mia);

        Assert.Equal(HttpStatusCode.Accepted, stranger.StatusCode);
        Assert.Equal(stranger.StatusCode, member.StatusCode);
        Assert.Equal(await stranger.Content.ReadAsByteArrayAsync(Token), await member.Content.ReadAsByteArrayAsync(Token));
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

    [Fact]
    public async Task Verify_RightCode_SignsInOnce()
    {
        var code = await _app.AskAndReadCodeAsync(Mia);
        var client = _app.NewClient();

        var first = await client.VerifyAsync("  MIA@example.com ", code);
        var second = await client.VerifyAsync(Mia, code);

        Assert.Equal(HttpStatusCode.OK, first.StatusCode);
        var me = await first.Content.ReadFromJsonAsync(RSipeJsonContext.Default.Me, Token);
        Assert.Equal(new Me(me!.Id, "Mia", Mia, UserRole.Member), me);
        Assert.NotEmpty(LoginKit.SessionTokenIn(first));
        await AssertNewCodeNeededAsync(second);
    }

    [Fact]
    public async Task Verify_TwoCallsWithTheRightCodeAtOnce_StartExactlyOneSession()
    {
        var code = await _app.AskAndReadCodeAsync(Mia);

        var answers = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => _app.NewClient().VerifyAsync(Mia, code)));

        Assert.Single(answers, answer => answer.StatusCode == HttpStatusCode.OK);
        Assert.Equal(1, await _app.WithDatabaseAsync(database => database.Sessions.CountAsync(Token)));
    }

    [Fact]
    public async Task Verify_FiveWrongTries_LockTheCode()
    {
        var code = await _app.AskAndReadCodeAsync(Mia);
        var wrong = code == "000000" ? "111111" : "000000";
        var client = _app.NewClient();

        for (var left = 4; left >= 1; left--)
        {
            var response = await client.VerifyAsync(Mia, wrong);
            Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
            Assert.Equal(new SignInFailure(SignInFailureReason.WrongCode, left), await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.SignInFailure, Token));
        }

        await AssertNewCodeNeededAsync(await client.VerifyAsync(Mia, wrong));
        await AssertNewCodeNeededAsync(await client.VerifyAsync(Mia, code));
    }

    // Every address gets a code row, so a stranger's wrong tries count exactly like a member's.
    [Fact]
    public async Task Verify_WrongCode_SameAnswerForStrangerAndMember()
    {
        var client = _app.NewClient();
        await client.AskCodeAsync(Stranger);
        await client.AskCodeAsync(Mia);
        await _app.Mail.WaitForAsync(Mia);

        var stranger = await client.VerifyAsync(Stranger, "123456");
        var member = await client.VerifyAsync(Mia, FakeMailSender.CodeIn(_app.Mail.Sent[0]) == "123456" ? "654321" : "123456");

        Assert.Equal(stranger.StatusCode, member.StatusCode);
        Assert.Equal(await stranger.Content.ReadAsStringAsync(Token), await member.Content.ReadAsStringAsync(Token));
    }

    [Fact]
    public async Task Verify_AfterTenMinutes_NeedsANewCode()
    {
        var code = await _app.AskAndReadCodeAsync(Mia);

        _app.Clock.Advance(TimeSpan.FromMinutes(10));

        await AssertNewCodeNeededAsync(await _app.NewClient().VerifyAsync(Mia, code));
    }

    [Fact]
    public async Task NewCode_ReplacesTheOlderOne()
    {
        var older = await _app.AskAndReadCodeAsync(Mia);
        _app.Clock.Advance(TimeSpan.FromSeconds(61));
        var newer = await _app.AskAndReadCodeAsync(Mia, mailNumber: 2);
        var client = _app.NewClient();

        if (older != newer)
            Assert.Equal(HttpStatusCode.BadRequest, (await client.VerifyAsync(Mia, older)).StatusCode);

        Assert.Equal(HttpStatusCode.OK, (await client.VerifyAsync(Mia, newer)).StatusCode);
    }

    [Fact]
    public async Task Verify_Invite_CreatesTheMemberAndClosesTheInvite()
    {
        var adminId = await _app.AddMemberAsync(AppFactory.AdminName, AppFactory.AdminEmail, UserRole.Admin);
        await _app.WithDatabaseAsync(async database =>
        {
            database.Invites.Add(new Invite { Name = "Ans", Email = "ans@example.com", Language = MailLanguage.Nl, InvitedById = adminId, CreatedAt = DateTime.UtcNow });
            return await database.SaveChangesAsync(Token);
        });

        var token = await _app.SignInAsync("ans@example.com");

        var me = await _app.ClientWithSession(token).GetFromJsonAsync(AccountPaths.Me, RSipeJsonContext.Default.Me, Token);
        Assert.Equal(("Ans", "ans@example.com", UserRole.Member), (me!.Name, me.Email, me.Role));
        var invite = await _app.WithDatabaseAsync(database => database.Invites.SingleAsync(Token));
        Assert.Equal(me.Id, invite.UserId);
        var user = await _app.WithDatabaseAsync(database => database.Users.SingleAsync(row => row.Id == me.Id, Token));
        Assert.Equal(MailLanguage.Nl, user.MailLanguage);
    }

    // R11: the admin setting's address signs in without an invite, as admin.
    [Fact]
    public async Task Verify_AdminSetting_CreatesTheAdmin()
    {
        var token = await _app.SignInAsync(AppFactory.AdminEmail);

        var me = await _app.ClientWithSession(token).GetFromJsonAsync(AccountPaths.Me, RSipeJsonContext.Default.Me, Token);
        Assert.Equal((AppFactory.AdminName, AppFactory.AdminEmail, UserRole.Admin), (me!.Name, me.Email, me.Role));
        Assert.Equal(HttpStatusCode.OK, (await _app.ClientWithSession(token).GetAsync(AccountPaths.People, Token)).StatusCode);
    }

    [Fact]
    public async Task AskCode_SameAddressWithinAMinute_Returns429WithRetryAfter()
    {
        var client = _app.NewClient();
        await client.AskCodeAsync(Mia);
        _app.Clock.Advance(TimeSpan.FromSeconds(20));

        var again = await client.AskCodeAsync(Mia);

        Assert.Equal(HttpStatusCode.TooManyRequests, again.StatusCode);
        Assert.Equal(TimeSpan.FromSeconds(40), again.Headers.RetryAfter?.Delta);
    }

    [Fact]
    public async Task AskCode_SixthCodeOfTheDay_Returns429_AlsoForAStranger()
    {
        foreach (var email in new[] { Mia, Stranger })
        {
            for (var i = 0; i < SignInOrchestrator.CodesPerDay; i++)
            {
                Assert.Equal(HttpStatusCode.Accepted, (await _app.NewClient().AskCodeAsync(email)).StatusCode);
                _app.Clock.Advance(TimeSpan.FromMinutes(2));
            }

            var sixth = await _app.NewClient().AskCodeAsync(email);

            Assert.Equal(HttpStatusCode.TooManyRequests, sixth.StatusCode);
            Assert.NotNull(sixth.Headers.RetryAfter?.Delta);
            _app.Clock.Advance(TimeSpan.FromDays(1));
        }
    }

    [Fact]
    public async Task AskCode_ElevenFromOneClientAddressInAnHour_Returns429()
    {
        var client = _app.NewClient("198.51.100.7");
        for (var i = 0; i < LoginEndpoints.CodeRequestsPerHour; i++)
            Assert.Equal(HttpStatusCode.Accepted, (await client.AskCodeAsync($"person{i}@example.com")).StatusCode);

        var eleventh = await client.AskCodeAsync("person-eleven@example.com");
        Assert.Equal(HttpStatusCode.TooManyRequests, eleventh.StatusCode);

        _app.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(HttpStatusCode.Accepted, (await client.AskCodeAsync("person-eleven@example.com")).StatusCode);
    }

    [Fact]
    public async Task Verify_ThirtyOneTriesFromOneClientAddressInAnHour_Returns429()
    {
        var client = _app.NewClient("198.51.100.8");
        for (var i = 0; i < LoginEndpoints.SignInTriesPerHour; i++)
            Assert.Equal(HttpStatusCode.BadRequest, (await client.VerifyAsync($"person{i}@example.com", "123456")).StatusCode);

        var answer = await client.VerifyAsync("person-last@example.com", "123456");

        Assert.Equal(HttpStatusCode.TooManyRequests, answer.StatusCode);
        Assert.NotNull(answer.Headers.RetryAfter?.Delta);
    }

    // The day's mails are counted in the database, before the address is looked at.
    [Fact]
    public async Task AskCode_TenMailsInADay_Returns429ForEveryAddress()
    {
        await _app.WithDatabaseAsync(async database =>
        {
            for (var i = 0; i < MailBudget.PerDay; i++)
                database.SentMails.Add(new SentMail { Kind = SentMailKind.Invite, SentAt = _app.Clock.GetUtcNow().UtcDateTime.AddHours(-23).AddMinutes(i) });
            return await database.SaveChangesAsync(Token);
        });

        var member = await _app.NewClient().AskCodeAsync(Mia);
        var stranger = await _app.NewClient().AskCodeAsync(Stranger);

        Assert.Equal(HttpStatusCode.TooManyRequests, member.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, stranger.StatusCode);
        Assert.Equal(TimeSpan.FromHours(1), member.Headers.RetryAfter?.Delta);

        _app.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(HttpStatusCode.Accepted, (await _app.NewClient().AskCodeAsync(Mia)).StatusCode);
    }

    private static async Task AssertNewCodeNeededAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(SignInFailureReason.NewCodeNeeded, (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.SignInFailure, Token))!.Reason);
    }

    private static string HeaderNames(HttpResponseMessage response) =>
        string.Join(",", response.Headers.Concat(response.Content.Headers).Select(header => header.Key).Order(StringComparer.Ordinal));
}

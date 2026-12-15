using Microsoft.EntityFrameworkCore;
using RSipe.App.Login;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Accounts;

namespace RSipe.App.Tests;

// Signing in with a code: the right and the wrong code, a new code, and who the new session belongs to.
public sealed class SignInVerifyTests : SignInBase
{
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

    // Each call uses up its try before the compare, so calls at the same time can't try more than 5 codes.
    [Fact]
    public async Task Verify_ManyWrongCodesAtOnce_StillLockAfterFiveTries()
    {
        var code = await _app.AskAndReadCodeAsync(Mia);
        var wrongCodes = Enumerable.Range(0, 12).Select(i => (123450 + i).ToString(System.Globalization.CultureInfo.InvariantCulture)).Where(wrong => wrong != code);

        var answers = await Task.WhenAll(wrongCodes.Select(wrong => _app.NewClient().VerifyAsync(Mia, wrong)));

        Assert.All(answers, answer => Assert.Equal(HttpStatusCode.BadRequest, answer.StatusCode));
        Assert.Equal(SignInRules.MaxTries, await _app.WithDatabaseAsync(database => database.SignInCodes.Select(row => row.Tries).SingleAsync(Token)));
        await AssertNewCodeNeededAsync(await _app.NewClient().VerifyAsync(Mia, code));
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
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.VerifyAsync(Mia, older)).StatusCode);
        }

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

    // The admin setting's address signs in without an invite, as admin.
    [Fact]
    public async Task Verify_AdminSetting_CreatesTheAdmin()
    {
        var token = await _app.SignInAsync(AppFactory.AdminEmail);

        var me = await _app.ClientWithSession(token).GetFromJsonAsync(AccountPaths.Me, RSipeJsonContext.Default.Me, Token);
        Assert.Equal((AppFactory.AdminName, AppFactory.AdminEmail, UserRole.Admin), (me!.Name, me.Email, me.Role));
        Assert.Equal(HttpStatusCode.OK, (await _app.ClientWithSession(token).GetAsync(AccountPaths.People, Token)).StatusCode);
    }

    private static async Task AssertNewCodeNeededAsync(HttpResponseMessage response)
    {
        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(SignInFailureReason.NewCodeNeeded, (await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.SignInFailure, Token))!.Reason);
    }
}

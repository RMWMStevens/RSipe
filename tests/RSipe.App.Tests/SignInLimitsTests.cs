using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Login;
using RSipe.App.Tests.Support;
using RSipe.DAL.Entities;

namespace RSipe.App.Tests;

// The limits on asking for a code and on signing in: per address, per day, and per client address.
public sealed class SignInLimitsTests : SignInBase
{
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
    public async Task AskCode_SeventhFromOneClientAddressInADay_Returns429()
    {
        var client = _app.NewClient("198.51.100.7");
        for (var i = 0; i < SignInOrchestrator.CodeRequestsPerDay; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await client.AskCodeAsync($"person{i}@example.com")).StatusCode);
        }

        var seventh = await client.AskCodeAsync("person-seven@example.com");
        Assert.Equal(HttpStatusCode.TooManyRequests, seventh.StatusCode);
        Assert.Equal(TimeSpan.FromDays(1), seventh.Headers.RetryAfter?.Delta);

        _app.Clock.Advance(TimeSpan.FromDays(1));
        Assert.Equal(HttpStatusCode.Accepted, (await client.AskCodeAsync("person-seven@example.com")).StatusCode);
    }

    // One connection usually gets a whole IPv6 /64, so its addresses share the limit.
    [Fact]
    public async Task AskCode_IPv6AddressesOfOneNetwork_ShareTheLimit()
    {
        for (var i = 1; i <= SignInOrchestrator.CodeRequestsPerDay; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await _app.NewClient($"2001:db8:5:6::{i:x}").AskCodeAsync($"person{i}@example.com")).StatusCode);
        }

        var sameNetwork = await _app.NewClient("2001:db8:5:6:ffff::1").AskCodeAsync("person-seven@example.com");
        var otherNetwork = await _app.NewClient("2001:db8:5:7::1").AskCodeAsync("person-eight@example.com");

        Assert.Equal(HttpStatusCode.TooManyRequests, sameNetwork.StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, otherNetwork.StatusCode);
    }

    [Fact]
    public async Task Verify_ThirtyOneTriesFromOneClientAddressInAnHour_Returns429()
    {
        var client = _app.NewClient("198.51.100.8");
        for (var i = 0; i < SignInOrchestrator.SignInTriesPerHour; i++)
        {
            Assert.Equal(HttpStatusCode.BadRequest, (await client.VerifyAsync($"person{i}@example.com", "123456")).StatusCode);
        }

        var answer = await client.VerifyAsync("person-last@example.com", "123456");

        Assert.Equal(HttpStatusCode.TooManyRequests, answer.StatusCode);
        Assert.NotNull(answer.Headers.RetryAfter?.Delta);
    }

    // The day's mails are counted in the database, before the address is looked at.
    [Fact]
    public async Task AskCode_TenMailsInADay_Returns429ForEveryAddress()
    {
        await UseUpTheDaysMailsAsync(TimeSpan.FromHours(23));

        var member = await _app.NewClient().AskCodeAsync(Mia);
        var stranger = await _app.NewClient().AskCodeAsync(Stranger);

        Assert.Equal(HttpStatusCode.TooManyRequests, member.StatusCode);
        Assert.Equal(HttpStatusCode.TooManyRequests, stranger.StatusCode);
        // Codes stop at 8 mails, so the third of the 10 must be a day old.
        var wait = TimeSpan.FromHours(1) + TimeSpan.FromMinutes(2);
        Assert.Equal(wait, member.Headers.RetryAfter?.Delta);

        _app.Clock.Advance(wait);
        Assert.Equal(HttpStatusCode.Accepted, (await _app.NewClient().AskCodeAsync(Mia)).StatusCode);
    }

    [Fact]
    public async Task AskCode_TwoKnownAddressesFromManyClients_LeaveAThirdMemberAbleToSignIn()
    {
        await _app.AddMemberAsync("Bas", "bas@example.com");
        await _app.AddMemberAsync("Noor", "noor@example.com");
        // Mia gets her 5 codes of the day. Bas gets 2, then 7 mails are out and his third would be above 6.
        foreach (var (email, codes) in new[] { (Mia, SignInOrchestrator.CodesPerDay), ("bas@example.com", 2) })
        {
            for (var i = 1; i <= codes; i++)
            {
                Assert.Equal(HttpStatusCode.Accepted, (await _app.NewClient().AskCodeAsync(email)).StatusCode);
                await _app.Mail.WaitForAsync(email, i);
                _app.Clock.Advance(TimeSpan.FromMinutes(2));
            }
        }

        Assert.Equal(HttpStatusCode.TooManyRequests, (await _app.NewClient().AskCodeAsync("bas@example.com")).StatusCode);

        Assert.Equal(HttpStatusCode.Accepted, (await _app.NewClient().AskCodeAsync("noor@example.com")).StatusCode);
        await _app.Mail.WaitForAsync("noor@example.com");
    }

    [Theory]
    [InlineData(Mia)]
    [InlineData(Stranger)]
    public async Task AskCode_ARepeatedAddress_Returns429FromSixMails_MemberOrNot(string email)
    {
        for (var i = 0; i < MailBudget.RepeatAfter; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await _app.NewClient().AskCodeAsync(email)).StatusCode);
            _app.Clock.Advance(TimeSpan.FromMinutes(2));
        }
        await RunQueuedWorkAsync();
        // A member's own codes are mails too.
        await AddMailsAsync(MailBudget.RepeatCodeMailLimit - _app.Mail.Sent.Count);

        Assert.Equal(HttpStatusCode.TooManyRequests, (await _app.NewClient().AskCodeAsync(email)).StatusCode);
        Assert.Equal(HttpStatusCode.Accepted, (await _app.NewClient().AskCodeAsync("new@example.com")).StatusCode);
    }

    // The mail goes out after the answer, so the send checks the address's limit again.
    [Fact]
    public async Task AskCode_MailsSentBetweenTheAnswerAndTheSend_StopTheMailAtTheSameLimit()
    {
        for (var i = 1; i <= MailBudget.RepeatAfter; i++)
        {
            await _app.NewClient().AskCodeAsync(Mia);
            await _app.Mail.WaitForAsync(Mia, i);
            _app.Clock.Advance(TimeSpan.FromMinutes(2));
        }

        var gate = new TaskCompletionSource();
        _app.Services.GetRequiredService<BackgroundWork>().Enqueue((_, _) => gate.Task);
        Assert.Equal(HttpStatusCode.Accepted, (await _app.NewClient().AskCodeAsync(Mia)).StatusCode);
        await AddMailsAsync(MailBudget.RepeatCodeMailLimit - MailBudget.RepeatAfter);
        gate.SetResult();
        await RunQueuedWorkAsync();

        Assert.Equal(MailBudget.RepeatAfter, _app.Mail.Sent.Count);
    }

    // Returns once the background runner has done everything queued before this call.
    private Task RunQueuedWorkAsync()
    {
        var done = new TaskCompletionSource();
        _app.Services.GetRequiredService<BackgroundWork>().Enqueue((_, _) =>
        {
            done.SetResult();
            return Task.CompletedTask;
        });
        return done.Task.WaitAsync(TimeSpan.FromSeconds(10), Token);
    }

    private Task<int> AddMailsAsync(int count) =>
        _app.WithDatabaseAsync(async database =>
        {
            for (var i = 0; i < count; i++)
            {
                database.SentMails.Add(new SentMail { Kind = SentMailKind.Invite, SentAt = _app.Clock.GetUtcNow().UtcDateTime });
            }
            return await database.SaveChangesAsync(Token);
        });
}

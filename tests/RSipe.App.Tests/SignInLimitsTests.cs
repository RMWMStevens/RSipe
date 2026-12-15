using RSipe.App.Login;
using RSipe.App.Tests.Support;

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
        for (var i = 0; i < SignInOrchestrator.CodeRequestsPerHour; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await client.AskCodeAsync($"person{i}@example.com")).StatusCode);
        }

        var eleventh = await client.AskCodeAsync("person-eleven@example.com");
        Assert.Equal(HttpStatusCode.TooManyRequests, eleventh.StatusCode);

        _app.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(HttpStatusCode.Accepted, (await client.AskCodeAsync("person-eleven@example.com")).StatusCode);
    }

    // One connection usually gets a whole IPv6 /64, so its addresses share the limit.
    [Fact]
    public async Task AskCode_IPv6AddressesOfOneNetwork_ShareTheLimit()
    {
        for (var i = 1; i <= SignInOrchestrator.CodeRequestsPerHour; i++)
        {
            Assert.Equal(HttpStatusCode.Accepted, (await _app.NewClient($"2001:db8:5:6::{i:x}").AskCodeAsync($"person{i}@example.com")).StatusCode);
        }

        var sameNetwork = await _app.NewClient("2001:db8:5:6:ffff::1").AskCodeAsync("person-eleven@example.com");
        var otherNetwork = await _app.NewClient("2001:db8:5:7::1").AskCodeAsync("person-twelve@example.com");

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
        Assert.Equal(TimeSpan.FromHours(1), member.Headers.RetryAfter?.Delta);

        _app.Clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(HttpStatusCode.Accepted, (await _app.NewClient().AskCodeAsync(Mia)).StatusCode);
    }
}

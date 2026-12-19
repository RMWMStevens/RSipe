using System.Buffers.Text;
using RSipe.Lib.Push;

namespace RSipe.Lib.Tests.Push;

// What a push subscription may hold. The endpoint matters most: the server sends a POST to it.
public sealed class PushRulesTests
{
    private static readonly string Key = Base64Url.EncodeToString([0x04, .. Enumerable.Repeat((byte)1, 64)]);
    private static readonly string Secret = Base64Url.EncodeToString(Enumerable.Repeat((byte)2, 16).ToArray());

    private static PushSubscriptionRequest Request(string endpoint = "https://fcm.googleapis.com/fcm/send/abc", int minutes = 1200, string language = "nl") =>
        new(endpoint, Key, Secret, minutes, language);

    [Theory]
    [InlineData("https://fcm.googleapis.com/fcm/send/abc")]
    [InlineData("https://jmt17.google.com/fcm/send/abc")]
    [InlineData("https://updates.push.services.mozilla.com/wpush/v2/abc")]
    [InlineData("https://wns2-am3p.notify.windows.com/w/?token=abc")]
    [InlineData("https://web.push.apple.com/abc")]
    public void TheBrowsersPushServices_AreTaken(string endpoint) => Assert.Null(PushRules.Problem(Request(endpoint)));

    [Theory]
    [InlineData("")]
    [InlineData("not an address")]
    [InlineData("http://fcm.googleapis.com/fcm/send/abc")]
    [InlineData("https://fcm.googleapis.com:8443/fcm/send/abc")]
    [InlineData("https://someone@fcm.googleapis.com/fcm/send/abc")]
    [InlineData("https://127.0.0.1/abc")]
    [InlineData("https://rsipe.com/api/v1/health")]
    [InlineData("https://fcm.googleapis.com.example.com/abc")]
    [InlineData("https://notify.windows.com.example.com/abc")]
    [InlineData("https://evilnotify.windows.com/abc")]
    public void AnyOtherAddress_IsRefused(string endpoint) => Assert.Equal("endpoint", PushRules.Problem(Request(endpoint)));

    [Fact]
    public void AnAddressThatIsTooLong_IsRefused() =>
        Assert.Equal("endpoint", PushRules.Problem(Request("https://fcm.googleapis.com/" + new string('a', PushRules.EndpointMax))));

    [Theory]
    [InlineData(0, null)]
    [InlineData(1425, null)]
    [InlineData(1440, "time")]
    [InlineData(-15, "time")]
    [InlineData(1210, "time")]
    public void TheTime_IsAQuarterOfAnHourOfTheDay(int minutes, string? problem) => Assert.Equal(problem, PushRules.Problem(Request(minutes: minutes)));

    [Theory]
    [InlineData(null, false, "purpose")]
    [InlineData(null, true, null)]
    [InlineData(1200, false, null)]
    [InlineData(1200, true, null)]
    public void ADevice_NeedsTheReminderOrTheInvitationNotices(int? minutes, bool invites, string? problem) =>
        Assert.Equal(problem, PushRules.Problem(new PushSubscriptionRequest("https://fcm.googleapis.com/fcm/send/abc", Key, Secret, minutes, "nl", invites)));

    [Fact]
    public void NoReminder_IsPastTheLastMinuteOfTheDay_SoTheTimeRuleRefusesIt() =>
        Assert.Equal("time", PushRules.Problem(Request(minutes: PushRules.NoReminder)));

    [Fact]
    public void BrokenKeys_AndAnotherLanguage_AreRefused()
    {
        var short65 = Base64Url.EncodeToString([0x04, 1, 2]);
        var compressed = Base64Url.EncodeToString(Enumerable.Repeat((byte)2, 65).ToArray());

        Assert.Equal("keys", PushRules.Problem(Request() with { P256dh = short65 }));
        Assert.Equal("keys", PushRules.Problem(Request() with { P256dh = compressed }));
        Assert.Equal("keys", PushRules.Problem(Request() with { Auth = "no base64url!" }));
        Assert.Equal("keys", PushRules.Problem(Request() with { Auth = null! }));
        Assert.Equal("language", PushRules.Problem(Request(language: "de")));
    }
}

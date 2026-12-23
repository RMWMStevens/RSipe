using System.Buffers.Text;
using System.Net.Http.Json;
using RSipe.Lib;
using RSipe.Lib.Push;

namespace RSipe.App.Tests.Support;

/// <summary>The push calls and the sample subscriptions that the push tests share.</summary>
internal static class PushKit
{
    public const string Endpoint = "https://fcm.googleapis.com/fcm/send/synthetic-device-1";

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    /// <summary>A browser's public key: the sender is fake, so only its form counts.</summary>
    public static string P256dh { get; } = Base64Url.EncodeToString([0x04, .. Enumerable.Repeat((byte)1, 64)]);

    public static string Auth { get; } = Base64Url.EncodeToString(Enumerable.Repeat((byte)2, 16).ToArray());

    /// <summary>A reminder at 20:00, in English.</summary>
    public static PushSubscriptionRequest Subscription(
        string endpoint = Endpoint, int? minutes = PushRules.DefaultMinutes, string language = "en", bool invites = false, bool joinRequests = false) =>
        new(endpoint, P256dh, Auth, minutes, language, invites, joinRequests);

    /// <summary>Only the group invitation notices: no freezer reminder.</summary>
    public static PushSubscriptionRequest InviteSubscription(string endpoint = Endpoint, string language = "en") =>
        Subscription(endpoint, minutes: null, language, invites: true);

    public static Task<HttpResponseMessage> PutSubscriptionAsync(this HttpClient client, PushSubscriptionRequest request) =>
        client.PutAsJsonAsync(PushPaths.Subscription, request, RSipeJsonContext.Default.PushSubscriptionRequest, Token);

    /// <summary>Saves the subscription, and expects it to work.</summary>
    public static async Task SubscribeAsync(this HttpClient client, PushSubscriptionRequest? request = null) =>
        Assert.Equal(HttpStatusCode.NoContent, (await client.PutSubscriptionAsync(request ?? Subscription())).StatusCode);
}

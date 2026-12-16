using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using RSipe.App.Tests.Support;
using RSipe.Lib.Push;
using RSipe.Providers.WebPush;

namespace RSipe.App.Tests;

// The Web Push sender: the encryption of RFC 8291 against the RFC's own example, the VAPID token of RFC 8292, and what
// the answers of a push service mean. No test reaches a real service.
public sealed class WebPushSenderTests
{
    private const string Endpoint = "https://updates.push.services.mozilla.com/wpush/v2/synthetic-device";

    // RFC 8291, section 5 and appendix A.
    private const string UserPublic = "BCVxsr7N_eNgVRqvHtD0zTZsEc6-VV-JvLexhqUzORcxaOzi6-AYWXvTBHm4bjyPjs7Vd8pZGH6SRpkNtoIAiw4";
    private const string ServerPublic = "BP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A8";
    private const string ServerPrivate = "yfWPiYE-n46HLnH0KqZOF1fJJU3MYrct3AELtAQ-oRw";
    private const string Secret = "BTBZMqHH6r4Tts7J_aSIgg";
    private const string Salt = "DGv6ra1nlYgDCS1FRnbzlw";

    private readonly TestClock _clock = new();
    private readonly LogCapture _logs = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    private static byte[] Bytes(string text) => Base64Url.DecodeFromChars(text);

    [Fact]
    public void Encrypt_GivesTheBodyOfTheRfcExample()
    {
        using var server = ECDiffieHellman.Create(P256.Parameters(Bytes(ServerPublic), Bytes(ServerPrivate)));

        var body = MessageEncryption.Encrypt(
            Encoding.ASCII.GetBytes("When I grow up, I want to be a watermelon"), Bytes(UserPublic), Bytes(Secret), server, Bytes(Salt));

        Assert.Equal(
            "DGv6ra1nlYgDCS1FRnbzlwAAEABBBP4z9KsN6nGRTbVYI_c7VJSPQTBtkgcy27mlmlMoZIIgDll6e3vCYLocInmYWAmS6TlzAC8wEqKK6PBru3jl7A_yl95bQpu6cVPTpK4Mqgkf1CXztLVBSt2Ks3oZwbuwXPXLWyouBWLVWGNWQexSgSxsj_Qulcy4a-fN",
            Base64Url.EncodeToString(body));
    }

    [Fact]
    public async Task Send_PostsTheEncryptedMessage_WithASignedToken()
    {
        var service = new PushService(HttpStatusCode.Created);
        var sender = Sender(service);
        var keys = sender.NewKeys();

        var outcome = await sender.SendAsync(Target(), keys, "{}"u8.ToArray(), TimeSpan.FromHours(4), Token);

        Assert.Equal(PushOutcome.Sent, outcome);
        Assert.Equal((HttpMethod.Post, new Uri(Endpoint)), (service.Method, service.Address));
        Assert.Equal(("14400", "high", "aes128gcm"), (service.Header("TTL"), service.Header("Urgency"), service.Header("Content-Encoding")));
        // Header (86 bytes), the two bytes of "{}", the delimiter and the tag.
        Assert.Equal(86 + 2 + 1 + 16, service.Body.Length);
        AssertToken(service.Header("Authorization"), keys, "https://updates.push.services.mozilla.com");
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, PushOutcome.Gone)]
    [InlineData(HttpStatusCode.Gone, PushOutcome.Gone)]
    [InlineData(HttpStatusCode.TooManyRequests, PushOutcome.Failed)]
    [InlineData(HttpStatusCode.InternalServerError, PushOutcome.Failed)]
    public async Task Send_TurnsTheAnswerIntoAnOutcome(HttpStatusCode status, PushOutcome expected)
    {
        var sender = Sender(new PushService(status));

        Assert.Equal(expected, await sender.SendAsync(Target(), sender.NewKeys(), [1], TimeSpan.FromHours(4), Token));
    }

    [Fact]
    public async Task Send_WhenTheServiceCantBeReached_Fails_AndTheLogHoldsNoAddress()
    {
        var sender = Sender(new PushService(null));

        Assert.Equal(PushOutcome.Failed, await sender.SendAsync(Target(), sender.NewKeys(), [1], TimeSpan.FromHours(4), Token));
        Assert.Contains(_logs.Lines, line => line.Contains("updates.push.services.mozilla.com"));
        Assert.DoesNotContain(_logs.Lines, line => line.Contains("synthetic-device"));
    }

    private static PushTarget Target() => new(Endpoint, UserPublic, Secret);

    private WebPushSender Sender(PushService service)
    {
        using var factory = LoggerFactory.Create(logging => logging.AddProvider(_logs));
        return new WebPushSender(new HttpClient(service), _clock, factory.CreateLogger<WebPushSender>());
    }

    // "vapid t={jwt}, k={public key}": the signature fits the key, for the service's origin, at most a day ahead.
    private void AssertToken(string authorization, VapidKeys keys, string audience)
    {
        Assert.StartsWith("vapid t=", authorization);
        var parts = authorization["vapid t=".Length..].Split(", k=");
        Assert.Equal(keys.PublicKey, parts[1]);

        var token = parts[0].Split('.');
        using var key = ECDsa.Create(P256.Parameters(Bytes(keys.PublicKey)));
        Assert.True(key.VerifyData(Encoding.ASCII.GetBytes(token[0] + "." + token[1]), Bytes(token[2]), HashAlgorithmName.SHA256));

        using var claims = JsonDocument.Parse(Bytes(token[1]));
        Assert.Equal(audience, claims.RootElement.GetProperty("aud").GetString());
        Assert.Equal("https://rsipe.com", claims.RootElement.GetProperty("sub").GetString());
        var expires = DateTimeOffset.FromUnixTimeSeconds(claims.RootElement.GetProperty("exp").GetInt64());
        Assert.InRange(expires - _clock.GetUtcNow(), TimeSpan.FromMinutes(1), TimeSpan.FromHours(24));
    }

    // A push service that answers with one status, or can't be reached with none.
    private sealed class PushService(HttpStatusCode? status) : HttpMessageHandler
    {
        private readonly Dictionary<string, string> _headers = new(StringComparer.OrdinalIgnoreCase);

        public HttpMethod? Method { get; private set; }

        public Uri? Address { get; private set; }

        public byte[] Body { get; private set; } = [];

        public string Header(string name) => _headers[name];

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            if (status is null)
            {
                throw new HttpRequestException("No route to the push service.");
            }

            Method = request.Method;
            Address = request.RequestUri;
            Body = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            foreach (var (name, values) in request.Headers.Concat(request.Content.Headers))
            {
                _headers[name] = string.Join(", ", values);
            }

            return new HttpResponseMessage(status.Value);
        }
    }
}

using System.Buffers.Text;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using Microsoft.Extensions.Logging;
using RSipe.Lib.Push;

namespace RSipe.Providers.WebPush;

/// <summary>
/// Sends a push: encrypts it for the browser (<see cref="MessageEncryption"/>) and posts it to the push service with
/// the server's <see cref="Vapid"/> token (RFC 8030). The log never holds the address: whoever has it can send to
/// that device.
/// </summary>
public sealed class WebPushSender(HttpClient http, TimeProvider clock, ILogger<WebPushSender> logger) : IPushSender
{
    public VapidKeys NewKeys()
    {
        using var key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
        var parameters = key.ExportParameters(includePrivateParameters: true);
        return new VapidKeys(Base64Url.EncodeToString(P256.PublicKey(parameters)), Base64Url.EncodeToString(parameters.D));
    }

    public async Task<PushOutcome> SendAsync(PushTarget target, VapidKeys keys, byte[] payload, TimeSpan timeToLive, CancellationToken cancellationToken)
    {
        var endpoint = new Uri(target.Endpoint);
        try
        {
            var body = MessageEncryption.Encrypt(payload, Base64Url.DecodeFromChars(target.P256dh), Base64Url.DecodeFromChars(target.Auth));
            using var request = new HttpRequestMessage(HttpMethod.Post, endpoint) { Content = new ByteArrayContent(body) };
            request.Content.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            request.Content.Headers.ContentEncoding.Add("aes128gcm");
            request.Headers.TryAddWithoutValidation("Authorization", Vapid.Authorization(endpoint, keys, clock.GetUtcNow()));
            request.Headers.TryAddWithoutValidation("TTL", ((long)timeToLive.TotalSeconds).ToString(CultureInfo.InvariantCulture));
            // High: a phone that sleeps may hold a normal push back.
            request.Headers.TryAddWithoutValidation("Urgency", "high");

            using var response = await http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if (response.IsSuccessStatusCode)
            {
                return PushOutcome.Sent;
            }

            if (response.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Gone)
            {
                return PushOutcome.Gone;
            }

            logger.LogWarning("Push service {Host} answered {StatusCode}", endpoint.Host, (int)response.StatusCode);
            return PushOutcome.Failed;
        }
        // A broken stored key is a CryptographicException; a time-out is a cancellation that the caller did not ask for.
        catch (Exception exception) when (exception is HttpRequestException or CryptographicException or FormatException
            || (exception is OperationCanceledException && !cancellationToken.IsCancellationRequested))
        {
            logger.LogWarning("Push service {Host} could not be reached: {Error}", endpoint.Host, exception.GetType().Name);
            return PushOutcome.Failed;
        }
    }
}

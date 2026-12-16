using System.Buffers.Text;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using RSipe.Lib.Push;

namespace RSipe.Providers.WebPush;

/// <summary>The <c>Authorization</c> header of a push (VAPID, RFC 8292): a short token, signed with the server's private key.</summary>
internal static class Vapid
{
    /// <summary>Who sends the push, for the push service to reach: the site.</summary>
    private const string Subject = "https://rsipe.com";

    // RFC 8292 allows at most 24 hours.
    private static readonly TimeSpan Lifetime = TimeSpan.FromHours(12);

    public static string Authorization(Uri endpoint, VapidKeys keys, DateTimeOffset now)
    {
        var header = Base64Url.EncodeToString("""{"typ":"JWT","alg":"ES256"}"""u8);
        var claims = Base64Url.EncodeToString(JsonSerializer.SerializeToUtf8Bytes(
            new Dictionary<string, object>
            {
                ["aud"] = endpoint.GetLeftPart(UriPartial.Authority),
                ["exp"] = (now + Lifetime).ToUnixTimeSeconds(),
                ["sub"] = Subject,
            }));
        var signed = header + "." + claims;

        using var key = ECDsa.Create(P256.Parameters(keys.PublicKey, keys.PrivateKey));
        // .NET's default signature form (r then s) is the one a JWT uses.
        var signature = Base64Url.EncodeToString(key.SignData(Encoding.ASCII.GetBytes(signed), HashAlgorithmName.SHA256));
        return $"vapid t={signed}.{signature}, k={keys.PublicKey}";
    }
}

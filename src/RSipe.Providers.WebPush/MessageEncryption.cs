using System.Buffers.Binary;
using System.Security.Cryptography;

namespace RSipe.Providers.WebPush;

/// <summary>
/// Encrypts a push message so that only the browser can read it: RFC 8291 (Web Push message encryption) in the
/// <c>aes128gcm</c> coding of RFC 8188, as one record. The names of the values are the ones of RFC 8291, section 3.4.
/// </summary>
internal static class MessageEncryption
{
    private const int SaltBytes = 16;
    private const int PublicKeyBytes = 65;
    private const int RecordSize = 4096;
    private const int TagBytes = 16;

    // The header: salt, record size (4 bytes), the length of the key id (1 byte) and the key id, which is our public key.
    private const int HeaderBytes = SaltBytes + 4 + 1 + PublicKeyBytes;

    /// <summary>
    /// The most bytes one message holds: a push service takes at least 4096 bytes of body (RFC 8030), and the header,
    /// the delimiter byte and the tag take their part of it.
    /// </summary>
    public const int PlaintextMax = RecordSize - HeaderBytes - 1 - TagBytes;

    /// <summary>Encrypts with a new key pair and salt, as every message must.</summary>
    public static byte[] Encrypt(byte[] plaintext, byte[] userPublicKey, byte[] authSecret)
    {
        using var server = ECDiffieHellman.Create(ECCurve.NamedCurves.nistP256);
        return Encrypt(plaintext, userPublicKey, authSecret, server, RandomNumberGenerator.GetBytes(SaltBytes));
    }

    /// <summary>For the RFC's test vector: the server's key pair and the salt are given.</summary>
    internal static byte[] Encrypt(byte[] plaintext, byte[] userPublicKey, byte[] authSecret, ECDiffieHellman server, byte[] salt)
    {
        ArgumentOutOfRangeException.ThrowIfGreaterThan(plaintext.Length, PlaintextMax, nameof(plaintext));

        var serverPublicKey = P256.PublicKey(server.ExportParameters(includePrivateParameters: false));
        using var user = ECDiffieHellman.Create(P256.Parameters(userPublicKey));

        // PRK_key = HMAC-SHA-256(auth_secret, ecdh_secret)
        var keyPrk = server.DeriveKeyFromHmac(user.PublicKey, HashAlgorithmName.SHA256, authSecret);
        byte[] keyInfo = [.. "WebPush: info\0"u8, .. userPublicKey, .. serverPublicKey];
        var inputKey = HKDF.Expand(HashAlgorithmName.SHA256, keyPrk, 32, keyInfo);

        var prk = HKDF.Extract(HashAlgorithmName.SHA256, inputKey, salt);
        var contentKey = HKDF.Expand(HashAlgorithmName.SHA256, prk, 16, "Content-Encoding: aes128gcm\0"u8.ToArray());
        var nonce = HKDF.Expand(HashAlgorithmName.SHA256, prk, 12, "Content-Encoding: nonce\0"u8.ToArray());

        // 0x02 marks the last (and here only) record.
        byte[] record = [.. plaintext, 0x02];
        var body = new byte[HeaderBytes + record.Length + TagBytes];
        salt.CopyTo(body, 0);
        BinaryPrimitives.WriteUInt32BigEndian(body.AsSpan(SaltBytes), RecordSize);
        body[SaltBytes + 4] = PublicKeyBytes;
        serverPublicKey.CopyTo(body, SaltBytes + 4 + 1);
        using var aes = new AesGcm(contentKey, TagBytes);
        aes.Encrypt(nonce, record, body.AsSpan(HeaderBytes, record.Length), body.AsSpan(HeaderBytes + record.Length, TagBytes));
        return body;
    }
}

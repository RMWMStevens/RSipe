using System.Buffers.Text;
using System.Security.Cryptography;

namespace RSipe.Providers.WebPush;

/// <summary>P-256 keys in the form Web Push writes them: a public key is the 65 bytes 0x04, X, Y, a private key the 32 bytes of D.</summary>
internal static class P256
{
    private const int Coordinate = 32;

    public static byte[] PublicKey(ECParameters parameters) => [0x04, .. parameters.Q.X!, .. parameters.Q.Y!];

    /// <summary>The parameters of a public key, with its private key when <paramref name="privateKey"/> is given.</summary>
    public static ECParameters Parameters(ReadOnlySpan<byte> publicKey, byte[]? privateKey = null) => new()
    {
        Curve = ECCurve.NamedCurves.nistP256,
        Q = new ECPoint { X = publicKey.Slice(1, Coordinate).ToArray(), Y = publicKey.Slice(1 + Coordinate, Coordinate).ToArray() },
        D = privateKey,
    };

    public static ECParameters Parameters(string publicKey, string privateKey) =>
        Parameters(Base64Url.DecodeFromChars(publicKey), Base64Url.DecodeFromChars(privateKey));
}

using System.Security.Cryptography;
using System.Text;

namespace RSipe.Lib.Translation;

/// <summary>
/// A short fingerprint of a text. A stored translation keeps the fingerprint of the text it was made from,
/// and shows only while the original still has that fingerprint.
/// </summary>
public static class TextHash
{
    public static string Of(string text) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(text)), 0, 8);
}

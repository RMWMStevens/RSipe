using System.Buffers.Text;
using System.Security.Cryptography;
using RSipe.DAL.Entities;

namespace RSipe.App.Sharing;

/// <summary>The secret code in a share link: 128 random bits from the system's cryptographic generator, as 22 base64url characters.</summary>
public static class ShareCode
{
    private const int Bytes = 16;

    public static string New() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(Bytes));

    /// <summary>Returns <see langword="true"/> for text that has the shape of a code, so a lookup is worth making.</summary>
    public static bool HasShape(string? code) =>
        code is { Length: ShareLink.CodeLength } && code.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
}

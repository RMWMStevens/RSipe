using System.Buffers.Text;
using System.Security.Cryptography;

namespace RSipe.Lib.Text;

/// <summary>A name that can't be guessed: 128 random bits from the system's cryptographic generator, as 22 base64url characters. Share codes, photo names and sign-in request ids use it.</summary>
public static class RandomName
{
    /// <summary>The length of a name.</summary>
    public const int Length = 22;

    private const int Bytes = 16;

    /// <summary>Returns a new random name.</summary>
    public static string New() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(Bytes));

    /// <summary>Returns <see langword="true"/> for text that has the shape of a name, so a lookup is worth making.</summary>
    public static bool HasShape(string? name) =>
        name is { Length: Length } && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '-' or '_');
}

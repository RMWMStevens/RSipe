using System.Buffers.Text;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using RSipe.Lib.Accounts;

namespace RSipe.App.Login;

/// <summary>Makes the codes and session tokens, and the hashes the database keeps of them.</summary>
public static class Secrets
{
    private const int TokenBytes = 32;

    private static readonly int CodeValues = (int)Math.Pow(10, SignInRules.CodeLength);

    /// <summary>Returns a code of <see cref="SignInRules.CodeLength"/> digits from a cryptographic random generator.</summary>
    public static string NewCode() =>
        RandomNumberGenerator.GetInt32(0, CodeValues).ToString($"D{SignInRules.CodeLength}", CultureInfo.InvariantCulture);

    /// <summary>Returns a session token: 32 random bytes in base64url.</summary>
    public static string NewToken() => Base64Url.EncodeToString(RandomNumberGenerator.GetBytes(TokenBytes));

    /// <summary>Returns SHA-256 of the text, in lower-case hex.</summary>
    public static string Hash(string text) => Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(text)));

    /// <summary>Returns the hash a code row keeps of an address: the address itself is never stored there.</summary>
    public static string EmailHash(string normalizedEmail) => Hash(normalizedEmail);

    /// <summary>Returns the hash a code row keeps of its code, tied to the address.</summary>
    public static string CodeHash(string emailHash, string code) => Hash($"{emailHash}:{code}");

    /// <summary>Compares two hashes in a time that does not depend on where they differ.</summary>
    public static bool SameHash(string a, string b) =>
        CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(a), Encoding.ASCII.GetBytes(b));
}

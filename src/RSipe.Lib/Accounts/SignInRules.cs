namespace RSipe.Lib.Accounts;

/// <summary>The fixed rules of sign-in, for the server and the client.</summary>
public static class SignInRules
{
    public const int CodeLength = 6;

    public const int MaxTries = 5;

    public const int NameMax = 80;

    public static readonly TimeSpan CodeLifetime = TimeSpan.FromMinutes(10);

    /// <summary>The minutes a code works, for the texts that say so.</summary>
    public static int CodeLifetimeMinutes => (int)CodeLifetime.TotalMinutes;

    /// <summary>How long to wait before the same address may ask for a new code.</summary>
    public static readonly TimeSpan CodeInterval = TimeSpan.FromMinutes(1);

    /// <summary>Returns <see langword="true"/> for text of exactly <see cref="CodeLength"/> ASCII digits.</summary>
    public static bool IsValidCode(string? code) => code is { Length: CodeLength } && code.All(char.IsAsciiDigit);

    /// <summary>
    /// Returns <see langword="true"/> for a name of 1 to <see cref="NameMax"/> characters on one line,
    /// without control characters.
    /// </summary>
    public static bool IsValidName(string? name) =>
        name is { Length: > 0 and <= NameMax } && !name.Any(char.IsControl);
}

namespace RSipe.Lib.Accounts;

/// <summary>The one way RSipe writes and checks an email address.</summary>
public static class EmailAddress
{
    /// <summary>The longest address SMTP allows (RFC 5321, section 4.5.3.1.3).</summary>
    public const int MaxLength = 254;

    /// <summary>Returns the address trimmed and in lower case, so one person has one address.</summary>
    public static string Normalize(string address) => address.Trim().ToLowerInvariant();

    /// <summary>
    /// Returns <see langword="true"/> for one <c>@</c> with text on both sides, a dot in the domain,
    /// no spaces or control characters, and at most <see cref="MaxLength"/> characters. The mail
    /// server decides the rest.
    /// </summary>
    public static bool IsValid(string? address)
    {
        if (address is null || address.Length is < 5 or > MaxLength)
            return false;

        var at = address.IndexOf('@', StringComparison.Ordinal);
        if (at < 1 || at != address.LastIndexOf('@') || at == address.Length - 1)
            return false;

        var domain = address.AsSpan(at + 1);
        var dot = domain.IndexOf('.');
        return dot > 0 && dot < domain.Length - 1 && !address.Any(c => char.IsWhiteSpace(c) || char.IsControl(c));
    }
}

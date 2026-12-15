namespace RSipe.Providers.Email;

/// <summary>
/// The settings under <c>Mail</c>. On the server the password comes from
/// <c>/etc/rsipe-com/app.env</c> as <c>Mail__Password</c>, never from the repo.
/// </summary>
public sealed class SmtpMailOptions
{
    public const string Section = "Mail";

    public string Host { get; set; } = "";

    /// <summary>465: TLS from the first byte, as Migadu offers it.</summary>
    public int Port { get; set; } = 465;

    public string User { get; set; } = "";

    public string Password { get; set; } = "";

    /// <summary>The sender's address, such as an address on rsipe.com.</summary>
    public string From { get; set; } = "";

    /// <summary>The settings that are empty, by their full names, such as <c>Mail:Host</c>.</summary>
    public IEnumerable<string> Missing()
    {
        if (string.IsNullOrWhiteSpace(Host))
        {
            yield return $"{Section}:{nameof(Host)}";
        }
        if (string.IsNullOrWhiteSpace(User))
        {
            yield return $"{Section}:{nameof(User)}";
        }
        if (string.IsNullOrWhiteSpace(Password))
        {
            yield return $"{Section}:{nameof(Password)}";
        }
        if (string.IsNullOrWhiteSpace(From))
        {
            yield return $"{Section}:{nameof(From)}";
        }
    }
}

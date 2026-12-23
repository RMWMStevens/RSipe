namespace RSipe.Providers.PrijsProfeet;

/// <summary>
/// The settings under <c>PrijsProfeet</c>. The defaults are the public API: it needs no key. A test points
/// <see cref="BaseAddress"/> and <see cref="LogoBaseAddress"/> at a fake.
/// </summary>
public sealed class PrijsProfeetOptions
{
    public const string Section = "PrijsProfeet";

    /// <summary>The name RSipe gives itself to the source, who ask for an honest one (never the words bot, crawler, spider or slurp).</summary>
    public const string UserAgent = "RSipe/1.0 (+https://rsipe.com)";

    public string BaseAddress { get; set; } = "https://www.prijsprofeet.nl";

    /// <summary>The host the logo files come from.</summary>
    public string LogoBaseAddress { get; set; } = "https://commons.wikimedia.org";

    /// <summary>The time one call may take.</summary>
    public int TimeoutSeconds { get; set; } = 40;
}

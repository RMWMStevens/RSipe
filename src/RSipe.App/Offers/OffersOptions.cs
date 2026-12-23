namespace RSipe.App.Offers;

/// <summary>The settings under <c>Offers</c>. The feature is off until <c>Offers:Enabled</c> is true: no fetch, no logos, no page.</summary>
public sealed class OffersOptions
{
    public const string Section = "Offers";

    public bool Enabled { get; set; }

    /// <summary>The folder of the snapshot file and the logo files. Empty: <c>offers</c> next to the database file.</summary>
    public string? Folder { get; set; }
}

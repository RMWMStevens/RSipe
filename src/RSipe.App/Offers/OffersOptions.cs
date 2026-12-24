namespace RSipe.App.Offers;

/// <summary>The settings under <c>Offers</c>. The feature is off until <c>Offers:Enabled</c> is true: no fetch, no logos, no page.</summary>
public sealed class OffersOptions
{
    public const string Section = "Offers";

    public bool Enabled { get; set; }

    /// <summary>True runs one fetch at a start, one minute after the start, for what is missing: chains without fresh
    /// offers and logos without a file. False by default; Production sets it.</summary>
    public bool FetchAtStart { get; set; }
}

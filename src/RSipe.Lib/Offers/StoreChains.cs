namespace RSipe.Lib.Offers;

/// <summary>The supermarket chains a member can pick, as flags on the account. The values are stored: never renumber them.</summary>
[Flags]
public enum StoreChains
{
    None = 0,
    AlbertHeijn = 1,
    Jumbo = 2,
    Lidl = 4,
    Plus = 8,
    Aldi = 16,
    Dirk = 32,
    Vomar = 64,
    Hoogvliet = 128,
    DekaMarkt = 256,
    Spar = 512,
    Poiesz = 1024,
    BoonsMarkt = 2048,
    Ekoplaza = 4096,
    Dagwinkel = 8192,
    AmazingOriental = 16384,
    Coop = 32768,
}

/// <summary>
/// The chains of <see cref="StoreChains"/>, largest first, with the key the offers source expects and the name
/// the page shows.
/// </summary>
public static class StoreChainList
{
    public sealed record Info(StoreChains Flag, string Key, string Name);

    public static readonly Info[] All =
    [
        new(StoreChains.AlbertHeijn, "albert_heijn", "Albert Heijn"),
        new(StoreChains.Jumbo, "jumbo", "Jumbo"),
        new(StoreChains.Lidl, "lidl", "Lidl"),
        new(StoreChains.Plus, "plus", "PLUS"),
        new(StoreChains.Aldi, "aldi", "Aldi"),
        new(StoreChains.Dirk, "dirk", "Dirk"),
        new(StoreChains.Vomar, "vomar", "Vomar"),
        new(StoreChains.Hoogvliet, "hoogvliet", "Hoogvliet"),
        new(StoreChains.DekaMarkt, "dekamarkt", "DekaMarkt"),
        new(StoreChains.Spar, "spar", "SPAR"),
        new(StoreChains.Poiesz, "poiesz", "Poiesz"),
        new(StoreChains.BoonsMarkt, "boons_markt", "Boon's Markt"),
        new(StoreChains.Ekoplaza, "ekoplaza", "Ekoplaza"),
        new(StoreChains.Dagwinkel, "dagwinkel", "Dagwinkel"),
        new(StoreChains.AmazingOriental, "amazing_oriental", "Amazing Oriental"),
        new(StoreChains.Coop, "coop", "Coop"),
    ];

    public static Info? OfKey(string key) => All.FirstOrDefault(chain => chain.Key == key);

    /// <summary>True when every bit of <paramref name="flags"/> is a known chain.</summary>
    public static bool IsKnown(StoreChains flags) =>
        (flags & ~All.Aggregate(StoreChains.None, (all, chain) => all | chain.Flag)) == StoreChains.None;
}

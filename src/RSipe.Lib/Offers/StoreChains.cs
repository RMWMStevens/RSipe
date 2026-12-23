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
/// the page shows. A chain without a logo file shows its name in the tile.
/// </summary>
public static class StoreChainList
{
    public sealed record Info(StoreChains Flag, string Key, string Name, bool HasLogo);

    public static readonly Info[] All =
    [
        new(StoreChains.AlbertHeijn, "albert_heijn", "Albert Heijn", true),
        new(StoreChains.Jumbo, "jumbo", "Jumbo", true),
        new(StoreChains.Lidl, "lidl", "Lidl", true),
        new(StoreChains.Plus, "plus", "PLUS", true),
        new(StoreChains.Aldi, "aldi", "Aldi", true),
        new(StoreChains.Dirk, "dirk", "Dirk", true),
        new(StoreChains.Vomar, "vomar", "Vomar", true),
        new(StoreChains.Hoogvliet, "hoogvliet", "Hoogvliet", true),
        new(StoreChains.DekaMarkt, "dekamarkt", "DekaMarkt", true),
        new(StoreChains.Spar, "spar", "SPAR", true),
        new(StoreChains.Poiesz, "poiesz", "Poiesz", false),
        new(StoreChains.BoonsMarkt, "boons_markt", "Boon's Markt", true),
        new(StoreChains.Ekoplaza, "ekoplaza", "Ekoplaza", true),
        new(StoreChains.Dagwinkel, "dagwinkel", "Dagwinkel", false),
        new(StoreChains.AmazingOriental, "amazing_oriental", "Amazing Oriental", true),
        new(StoreChains.Coop, "coop", "Coop", true),
    ];

    public static Info? OfKey(string key) => All.FirstOrDefault(chain => chain.Key == key);

    public static Info? OfFlag(StoreChains flag) => All.FirstOrDefault(chain => chain.Flag == flag);

    /// <summary>The flags of the keys, ignoring keys that are not a chain.</summary>
    public static StoreChains FlagsOf(IEnumerable<string> keys)
    {
        var flags = StoreChains.None;
        foreach (var key in keys)
        {
            if (OfKey(key) is { } chain)
            {
                flags |= chain.Flag;
            }
        }

        return flags;
    }

    /// <summary>The keys of the flags, in the order of <see cref="All"/>.</summary>
    public static string[] KeysOf(StoreChains flags) =>
        All.Where(chain => flags.HasFlag(chain.Flag)).Select(chain => chain.Key).ToArray();

    /// <summary>True when every bit of <paramref name="flags"/> is a known chain.</summary>
    public static bool IsKnown(StoreChains flags) =>
        (flags & ~All.Aggregate(StoreChains.None, (all, chain) => all | chain.Flag)) == StoreChains.None;
}

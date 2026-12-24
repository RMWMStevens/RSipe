using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Offers;

/// <summary>
/// One ingredient of the catalogue as the offer matching reads it: its Dutch names, its section, whether it is a
/// staple and the weight of one piece. The server builds these from the database rows.
/// </summary>
public sealed record OfferIngredient(
    int Id,
    string? NameNl,
    string? PluralNl,
    string? ShortNames,
    SupermarketSection? Section,
    bool IsStaple,
    decimal? GramsPerPiece);

/// <summary>One row of the offers source, with the fields the matching and the prices read.</summary>
public sealed record OfferProductRow(
    string ProductId,
    string Retailer,
    string Name,
    string? Brand,
    decimal? Price,
    decimal? OriginalPrice,
    decimal? LoyaltyPrice,
    string? LoyaltyProgram,
    int? MultiBuyQuantity,
    decimal? MultiBuyPrice,
    string? Quantity,
    string? UnifiedCategory,
    DateOnly? ValidFrom,
    DateOnly? ValidUntil);

/// <summary>The unit of an offer's pack, parsed from its quantity text.</summary>
public enum OfferPackUnit
{
    Gram,
    Millilitre,
}

/// <summary>
/// An offer of one chain, matched to an ingredient and ready to show: the price the member pays per item, the price
/// before, and the deal as data, so the client writes it in the member's language and currency format.
/// </summary>
/// <param name="Price">What one item costs with the offer: the loyalty price when that is lower, else the offer price. At Aldi a multi-buy's price is the bundle total, so it is divided by the quantity.</param>
/// <param name="NormalPrice">The price before the offer, per item.</param>
/// <param name="LoyaltyProgram">The programme <see cref="Price"/> needs, such as "Lidl Plus"; null when the offer price needs no card.</param>
/// <param name="MultiBuyQuantity">The bundle the offer names, such as 2 for "2 for €3.50"; null when there is none.</param>
/// <param name="MultiBuyPrice">What the whole bundle costs at the till.</param>
/// <param name="PackAmount">The content of the pack the offer is sold in, in <see cref="PackUnit"/>; null when the quantity text gives none.</param>
/// <param name="ValidFrom">The first day the offer runs, or null when the source gives none: the offer then never shows.</param>
/// <param name="ValidUntil">The last day the offer runs, or null when it has no end date.</param>
public sealed record OfferDeal(
    string ChainKey,
    string ProductId,
    string ProductName,
    decimal Price,
    decimal NormalPrice,
    string? LoyaltyProgram,
    int? MultiBuyQuantity,
    decimal? MultiBuyPrice,
    decimal? PackAmount,
    OfferPackUnit? PackUnit,
    DateOnly? ValidFrom,
    DateOnly? ValidUntil);

/// <summary>An offer matched to one ingredient, as the snapshot file keeps it.</summary>
public sealed record MatchedOffer(int IngredientId, OfferDeal Deal);

/// <summary>One chain in the snapshot file: when it was fetched, whether its offers are too old, and its matched offers.</summary>
/// <param name="Past">
/// Offers that ended or left the source (<see cref="OfferHistory"/>), for the euros off of a meal cooked on an earlier
/// day. They never show as an offer. Null in a file of an earlier release, which also leaves it unread.
/// </param>
public sealed record ChainSnapshot(string Key, DateTime FetchedAt, bool Down, List<MatchedOffer> Offers, List<MatchedOffer>? Past = null);

/// <summary>The snapshot file beside the database: the matched offers of every chain, so a restart shows them without a fetch.</summary>
public sealed record OfferSnapshotFile(int Version, List<ChainSnapshot> Chains)
{
    public const int CurrentVersion = 1;
}

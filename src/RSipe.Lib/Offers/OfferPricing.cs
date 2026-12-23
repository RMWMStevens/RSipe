using System.Text.RegularExpressions;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Offers;

/// <summary>
/// The prices of an offer and the packs a recipe needs: which price counts (R8), the pack the offer is sold in,
/// how many packs a line needs, and the offer that costs least for an ingredient over the member's chains (R13).
/// </summary>
public static partial class OfferPricing
{
    /// <summary>
    /// The price the member pays per item and the price before, or null when the offer is not lower than its normal
    /// price. A loyalty price lower than the price counts with the price as its normal price (Lidl Plus); otherwise
    /// the offer price must be lower than the was-price.
    /// </summary>
    public static (decimal Price, decimal NormalPrice, string? LoyaltyProgram)? Prices(OfferProductRow row)
    {
        if (row.LoyaltyPrice is { } loyalty && row.Price is { } price && loyalty < price)
        {
            return (PerItem(loyalty, row), PerItem(price, row), row.LoyaltyProgram);
        }

        if (row.Price is { } offer && row.OriginalPrice is { } was && offer < was)
        {
            return (PerItem(offer, row), PerItem(was, row), null);
        }

        return null;
    }

    // The source's docs: the price is per item, except at Aldi in the Netherlands, where a multi-buy's price is
    // the bundle total. There the per-item price is the price divided by the quantity.
    private static decimal PerItem(decimal price, OfferProductRow row) =>
        row.Retailer == "aldi" && row.MultiBuyQuantity is > 1 ? price / row.MultiBuyQuantity.Value : price;

    /// <summary>
    /// The pack the offer is sold in, parsed from its quantity text ("ca. 250 g", "1 kg", "33 cl"), or null when
    /// the text gives none. Grams and millilitres only: a pack in pieces cannot be compared with a line.
    /// </summary>
    public static (decimal Amount, OfferPackUnit Unit)? Pack(string? quantity)
    {
        if (string.IsNullOrWhiteSpace(quantity))
        {
            return null;
        }

        var match = PackRegex().Match(quantity.ToLowerInvariant());
        if (!match.Success)
        {
            return null;
        }

        if (!decimal.TryParse(match.Groups[1].Value.Replace(',', '.'), System.Globalization.NumberStyles.Number, System.Globalization.CultureInfo.InvariantCulture, out var amount))
        {
            // A number too long for a decimal: the pack is unknown, not a crashed run.
            return null;
        }

        return match.Groups[2].Value switch
        {
            "kg" => (amount * 1000, OfferPackUnit.Gram),
            "g" or "gram" => (amount, OfferPackUnit.Gram),
            "l" => (amount * 1000, OfferPackUnit.Millilitre),
            "cl" => (amount * 10, OfferPackUnit.Millilitre),
            "ml" => (amount, OfferPackUnit.Millilitre),
            _ => null,
        };
    }

    /// <summary>
    /// How many packs of the offer a line needs: the line's amount divided by the pack, rounded up. A line in
    /// pieces turns into grams with the catalogue's weight per piece. One pack when the units cannot be compared
    /// or the offer gives no pack.
    /// </summary>
    public static int Packs(decimal amount, Unit unit, decimal? gramsPerPiece, decimal? packAmount, OfferPackUnit? packUnit)
    {
        if (packAmount is not { } knownAmount || knownAmount <= 0 || packUnit is not { } knownUnit)
        {
            return 1;
        }

        var needed = unit switch
        {
            Unit.Gram when knownUnit == OfferPackUnit.Gram => amount,
            Unit.Kilogram when knownUnit == OfferPackUnit.Gram => amount * 1000,
            Unit.Millilitre when knownUnit == OfferPackUnit.Millilitre => amount,
            Unit.Litre when knownUnit == OfferPackUnit.Millilitre => amount * 1000,
            Unit.Piece when knownUnit == OfferPackUnit.Gram && gramsPerPiece is { } perPiece => amount * perPiece,
            _ => -1,
        };
        return needed < 0 ? 1 : Math.Max(1, (int)Math.Ceiling(needed / knownAmount));
    }

    /// <summary>
    /// The offer that costs least for the amounts of one ingredient, over the deals given: per deal the packs each
    /// amount needs, and the total cost and saving over all of them. Ties go to the larger saving. Null when there
    /// are no deals.
    /// </summary>
    public static OfferChoice? BestOffer(IReadOnlyList<(decimal Amount, Unit Unit)> amounts, decimal? gramsPerPiece, IReadOnlyList<OfferDeal> deals)
    {
        OfferChoice? best = null;
        foreach (var deal in deals)
        {
            var cost = 0m;
            var saving = 0m;
            foreach (var (amount, unit) in amounts)
            {
                var packs = Packs(amount, unit, gramsPerPiece, deal.PackAmount, deal.PackUnit);
                cost += packs * deal.Price;
                saving += packs * (deal.NormalPrice - deal.Price);
            }

            if (best is null || cost < best.Cost || (cost == best.Cost && saving > best.Saving))
            {
                best = new OfferChoice(deal, cost, saving);
            }
        }

        return best;
    }

    /// <summary>The chosen offer for an ingredient: the deal, what the amounts cost with it, and the euros off.</summary>
    public sealed record OfferChoice(OfferDeal Deal, decimal Cost, decimal Saving);

    [GeneratedRegex(@"^\s*(?:ca\.?\s*)?(\d+(?:[.,]\d+)?)\s*(kg|gram|g|ml|cl|l)\b", RegexOptions.IgnoreCase)]
    private static partial Regex PackRegex();
}

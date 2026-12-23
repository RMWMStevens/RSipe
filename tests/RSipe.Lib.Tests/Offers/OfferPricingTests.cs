using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Offers;

public sealed class OfferPricingTests
{
    private static OfferProductRow Row(
        decimal? price = 1.50m,
        decimal? original = 2.50m,
        decimal? loyalty = null,
        string? loyaltyProgram = null,
        int? multiQuantity = null,
        decimal? multiPrice = null,
        string retailer = "jumbo") =>
        new("p1", retailer, "Courgette", null, price, original, loyalty, loyaltyProgram, multiQuantity, multiPrice, "250 g", "groente-fruit", new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 27));

    private static OfferDeal Deal(
        string chain = "jumbo",
        decimal price = 1.50m,
        decimal normal = 2.50m,
        decimal? packAmount = 250m,
        OfferPackUnit? packUnit = OfferPackUnit.Gram) =>
        new(chain, "p1", "Courgette", price, normal, null, null, null, packAmount, packUnit, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 27));

    [Fact]
    public void Prices_ALowerOfferPrice_GivesTheOfferAndTheWasPrice()
    {
        var (price, normal, program) = OfferPricing.Prices(Row())!.Value;
        Assert.Equal(1.50m, price);
        Assert.Equal(2.50m, normal);
        Assert.Null(program);
    }

    [Fact]
    public void Prices_ANullWasPrice_GivesNothing()
    {
        Assert.Null(OfferPricing.Prices(Row(original: null)));
    }

    [Fact]
    public void Prices_ANotLowerPrice_GivesNothing()
    {
        Assert.Null(OfferPricing.Prices(Row(price: 2.50m, original: 2.50m)));
        Assert.Null(OfferPricing.Prices(Row(price: 3m, original: 2.50m)));
    }

    [Fact]
    public void Prices_ALowerLoyaltyPrice_CountsWithThePriceAsNormal()
    {
        var (price, normal, program) = OfferPricing.Prices(Row(loyalty: 1m, loyaltyProgram: "Lidl Plus", retailer: "lidl"))!.Value;
        Assert.Equal(1m, price);
        Assert.Equal(1.50m, normal);
        Assert.Equal("Lidl Plus", program);
    }

    [Fact]
    public void Prices_ALoyaltyPriceThatIsNotLower_FallsBackToTheWasPrice()
    {
        var (price, normal, program) = OfferPricing.Prices(Row(loyalty: 2m, loyaltyProgram: "Lidl Plus", retailer: "lidl"))!.Value;
        Assert.Equal(1.50m, price);
        Assert.Equal(2.50m, normal);
        Assert.Null(program);
    }

    [Fact]
    public void Prices_AtAldiAMultiBuyPriceIsTheBundleTotal_SoItIsDivided()
    {
        var (price, _, _) = OfferPricing.Prices(Row(price: 3.50m, original: 5m, multiQuantity: 2, multiPrice: 3.50m, retailer: "aldi"))!.Value;
        Assert.Equal(1.75m, price);
    }

    [Fact]
    public void Prices_AtAnotherChainAMultiBuyPriceIsPerItem()
    {
        var (price, _, _) = OfferPricing.Prices(Row(price: 1.75m, original: 2.50m, multiQuantity: 2, multiPrice: 3.50m))!.Value;
        Assert.Equal(1.75m, price);
    }

    [Theory]
    [InlineData("250 g", 250, OfferPackUnit.Gram)]
    [InlineData("ca. 1 kg", 1000, OfferPackUnit.Gram)]
    [InlineData("500 gram", 500, OfferPackUnit.Gram)]
    [InlineData("1 l", 1000, OfferPackUnit.Millilitre)]
    [InlineData("1,5 liter", 1500, OfferPackUnit.Millilitre)]
    [InlineData("33 cl", 330, OfferPackUnit.Millilitre)]
    [InlineData("750 ml", 750, OfferPackUnit.Millilitre)]
    [InlineData("1,5 kg", 1500, OfferPackUnit.Gram)]
    public void Pack_ParsesTheQuantityText(string quantity, decimal amount, OfferPackUnit unit)
    {
        var pack = OfferPricing.Pack(quantity);
        Assert.NotNull(pack);
        Assert.Equal(amount, pack.Value.Amount);
        Assert.Equal(unit, pack.Value.Unit);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("2 st")]
    [InlineData("een zak")]
    [InlineData("99999999999999999999999999999999 g")]
    public void Pack_WithoutAnAmount_GivesNull(string? quantity)
    {
        Assert.Null(OfferPricing.Pack(quantity));
    }

    [Fact]
    public void Packs_RoundsUp()
    {
        Assert.Equal(2, OfferPricing.Packs([(300m, Unit.Gram)], null, 250m, OfferPackUnit.Gram));
        Assert.Equal(1, OfferPricing.Packs([(250m, Unit.Gram)], null, 250m, OfferPackUnit.Gram));
        Assert.Equal(4, OfferPricing.Packs([(1m, Unit.Kilogram)], null, 250m, OfferPackUnit.Gram));
    }

    [Fact]
    public void Packs_PiecesTurnIntoGramsWithTheCatalogueWeight()
    {
        Assert.Equal(2, OfferPricing.Packs([(4m, Unit.Piece)], 80m, 250m, OfferPackUnit.Gram)); // 320 g
        Assert.Equal(1, OfferPricing.Packs([(3m, Unit.Piece)], 80m, 500m, OfferPackUnit.Gram)); // 240 g
    }

    [Fact]
    public void Packs_LinesInTwoUnits_AreAddedUpAndRoundedOnce()
    {
        // 500 g and 2 pieces of 100 g are 700 g: one pack of 1 kg.
        Assert.Equal(1, OfferPricing.Packs([(500m, Unit.Gram), (2m, Unit.Piece)], 100m, 1000m, OfferPackUnit.Gram));
        // A line that cannot be compared adds nothing.
        Assert.Equal(1, OfferPricing.Packs([(200m, Unit.Gram), (1m, Unit.Litre)], null, 250m, OfferPackUnit.Gram));
    }

    [Fact]
    public void Packs_UnitsThatCannotBeCompared_GiveOnePack()
    {
        Assert.Equal(1, OfferPricing.Packs([(300m, Unit.Gram)], null, 250m, OfferPackUnit.Millilitre));
        Assert.Equal(1, OfferPricing.Packs([(300m, Unit.Millilitre)], null, 250m, OfferPackUnit.Gram));
        Assert.Equal(1, OfferPricing.Packs([(3m, Unit.Piece)], null, 250m, OfferPackUnit.Gram));
        Assert.Equal(1, OfferPricing.Packs([(3m, Unit.Piece)], 80m, 250m, OfferPackUnit.Millilitre));
        Assert.Equal(1, OfferPricing.Packs([(300m, Unit.Gram)], null, null, null));
    }

    [Fact]
    public void BestOffer_TheLeastCostForThePacksTheRecipeNeeds()
    {
        // Jumbo: 2 packs of 250 g at €1.50 = €3.00, €2.00 off. Lidl: 1 pack of 500 g at €2.20 = €2.20, €0.60 off.
        var jumbo = Deal("jumbo", 1.50m, 2.50m, 250m);
        var lidl = Deal("lidl", 2.20m, 2.80m, 500m);
        var best = OfferPricing.BestOffer([(300m, Unit.Gram)], null, [jumbo, lidl]);

        Assert.NotNull(best);
        Assert.Equal("lidl", best.Deal.ChainKey);
        Assert.Equal(2.20m, best.Cost);
        Assert.Equal(0.60m, best.Saving);
    }

    [Fact]
    public void BestOffer_TheSavingIsPacksTimesTheDifference()
    {
        var deal = Deal("jumbo", 1.50m, 2.50m, 250m);
        var best = OfferPricing.BestOffer([(300m, Unit.Gram)], null, [deal]);

        Assert.NotNull(best);
        Assert.Equal(3.00m, best.Cost);
        Assert.Equal(2.00m, best.Saving);
    }

    [Fact]
    public void BestOffer_WithoutDeals_GivesNull()
    {
        Assert.Null(OfferPricing.BestOffer([(300m, Unit.Gram)], null, []));
    }
}

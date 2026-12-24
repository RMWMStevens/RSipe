using RSipe.Lib.Ingredients;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Offers;

public sealed class MainIngredientTests
{
    private static readonly OfferIngredient Garlic = new(1, "knoflook", null, null, SupermarketSection.SoupsSaucesHerbsOil, true, 5);
    private static readonly OfferIngredient Basil = new(2, "basilicum", null, null, SupermarketSection.SoupsSaucesHerbsOil, false, 1);
    private static readonly OfferIngredient CurryPaste = new(3, "currypasta", null, null, SupermarketSection.SoupsSaucesHerbsOil, false, 15);
    private static readonly OfferIngredient Flour = new(4, "bloem", null, null, SupermarketSection.Baking, true, null);
    private static readonly OfferIngredient Onion = new(5, "ui", "uien", null, SupermarketSection.VegetablesFruit, false, 80);
    private static readonly OfferIngredient Milk = new(6, "melk", null, null, SupermarketSection.DairyEggs, false, null);

    [Fact]
    public void IsMain_Garlic_AStaple_IsNotMain()
    {
        Assert.False(MainIngredient.IsMain(Garlic, 2m, Unit.Piece));
    }

    [Fact]
    public void IsMain_Basil_TheHerbsAndSaucesSection_IsNotMain()
    {
        Assert.False(MainIngredient.IsMain(Basil, 15m, Unit.Gram));
    }

    [Fact]
    public void IsMain_CurryPaste_ASpoonLine_IsNotMain()
    {
        Assert.False(MainIngredient.IsMain(CurryPaste, 2m, Unit.Tablespoon));
    }

    [Fact]
    public void IsMain_Flour_TheBakingSection_IsNotMain()
    {
        Assert.False(MainIngredient.IsMain(Flour, 250m, Unit.Gram));
    }

    [Fact]
    public void IsMain_AnOrdinaryLine_IsMain()
    {
        Assert.True(MainIngredient.IsMain(Onion, 2m, Unit.Piece));
        Assert.True(MainIngredient.IsMain(Onion, 150m, Unit.Gram));
        Assert.True(MainIngredient.IsMain(Milk, 250m, Unit.Millilitre));
    }

    [Fact]
    public void IsMain_UnderFiftyGramsKnown_IsNotMain()
    {
        Assert.False(MainIngredient.IsMain(Onion, 30m, Unit.Gram));
        Assert.False(MainIngredient.IsMain(Onion, 0.5m, Unit.Piece)); // 0.5 x 80 g = 40 g
    }

    [Fact]
    public void IsMain_APieceWithoutAKnownWeight_CountsAsHeavy()
    {
        var unknown = new OfferIngredient(7, "pompoen", null, null, SupermarketSection.VegetablesFruit, false, null);
        Assert.True(MainIngredient.IsMain(unknown, 1m, Unit.Piece));
    }

    [Fact]
    public void IsMain_NoAmountOrNoUnit_IsNotMain()
    {
        Assert.False(MainIngredient.IsMain(Onion, null, Unit.Gram));
        Assert.False(MainIngredient.IsMain(Onion, 0m, Unit.Gram));
        Assert.False(MainIngredient.IsMain(Onion, 100m, Unit.None));
        Assert.False(MainIngredient.IsMain(Onion, 1m, Unit.Pinch));
        Assert.False(MainIngredient.IsMain(Onion, 1m, Unit.Teaspoon));
    }

    [Fact]
    public void IsMain_AnIngredientWithoutASection_IsNotMain()
    {
        var noSection = new OfferIngredient(8, "ui", null, null, null, false, 80);
        Assert.False(MainIngredient.IsMain(noSection, 100m, Unit.Gram));
    }
}

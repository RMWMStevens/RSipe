using RSipe.Lib.Ingredients;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Offers;

public sealed class OfferMatcherTests
{
    private static readonly OfferIngredient Courgette = new(1, "courgette", "courgettes", null, SupermarketSection.VegetablesFruit, false, 200);
    private static readonly OfferIngredient Garlic = new(2, "knoflook", null, null, SupermarketSection.SoupsSaucesHerbsOil, true, 5);
    private static readonly OfferIngredient Strawberry = new(3, "aardbei", "aardbeien", null, SupermarketSection.VegetablesFruit, false, 10);
    private static readonly OfferIngredient Cumin = new(4, "komijn", null, null, SupermarketSection.SoupsSaucesHerbsOil, true, 2);
    private static readonly OfferIngredient Cheese = new(5, "kaas", "kazen", null, SupermarketSection.CheeseColdCuts, false, null);
    private static readonly OfferIngredient Steak = new(6, "biefstuk", "biefstukken", null, SupermarketSection.MeatFishVegetarian, false, 150);
    private static readonly OfferIngredient Mince = new(7, "gehakt", null, null, SupermarketSection.MeatFishVegetarian, false, null);

    private static OfferProductRow Row(string name, string? brand = null, string? category = "groente-fruit") =>
        new("p1", "jumbo", name, brand, 1m, 2m, null, null, null, null, "250 g", category, new DateOnly(2026, 12, 21), new DateOnly(2026, 12, 27));

    private static IReadOnlyList<int> Match(OfferProductRow row, params OfferIngredient[] ingredients) =>
        new OfferMatcher(ingredients).Match(row);

    [Fact]
    public void Match_NameIsAllTheProductSays_GivesTheIngredient()
    {
        Assert.Equal([Courgette.Id], Match(Row("Courgette"), Courgette));
    }

    [Fact]
    public void Match_NeutralWordsBesideTheName_StillMatch()
    {
        Assert.Equal([Courgette.Id], Match(Row("Mini courgette biologisch vers"), Courgette));
    }

    [Fact]
    public void Match_BrandWordsBesideTheName_StillMatch()
    {
        Assert.Equal([Courgette.Id], Match(Row("McCain courgette", brand: "McCain"), Courgette));
    }

    [Fact]
    public void Match_ANumberBesideTheName_StillMatch()
    {
        Assert.Equal([Courgette.Id], Match(Row("Courgette 250 g"), Courgette));
    }

    [Fact]
    public void Match_SauceWithGarlic_MatchesNothing()
    {
        Assert.Empty(Match(Row("Saus met knoflook", category: "soepen-conserven-sauzen"), Garlic));
    }

    [Fact]
    public void Match_IceCreamWithStrawberry_MatchesNothing()
    {
        Assert.Empty(Match(Row("Roomijs met aardbei", category: "diepvries"), Strawberry));
    }

    [Fact]
    public void Match_CheeseWithCumin_MatchesNothing()
    {
        Assert.Empty(Match(Row("Kaas met komijn", category: "kaas"), Cheese, Cumin));
    }

    [Fact]
    public void Match_PlantBasedSteak_MatchesNothingWhenTheNameSaysMoreThanTheBrand()
    {
        Assert.Empty(Match(Row("Plant-based biefstuk", brand: "Redefine", category: "vega"), Steak));
    }

    [Fact]
    public void Match_ProductWithTwoIngredients_MatchesNothing()
    {
        Assert.Empty(Match(Row("Courgette gehakt", category: "vlees"), Courgette, Mince));
    }

    [Fact]
    public void Match_CategoryThatDoesNotFitTheSection_MatchesNothing()
    {
        Assert.Empty(Match(Row("Courgette", category: "ontbijt"), Courgette));
    }

    [Fact]
    public void Match_IngredientWithoutASection_MatchesNothing()
    {
        var noSection = new OfferIngredient(8, "courgette", null, null, null, false, null);
        Assert.Empty(Match(Row("Courgette"), noSection));
    }

    [Fact]
    public void Match_TwoOwnersOfOneName_BothMatch()
    {
        var other = new OfferIngredient(9, "courgette", null, null, SupermarketSection.VegetablesFruit, false, null);
        Assert.Equal([Courgette.Id, other.Id], Match(Row("Courgette"), Courgette, other));
    }

    [Fact]
    public void Match_ThreeOwnersOfOneName_MatchesNothing()
    {
        var second = new OfferIngredient(9, "courgette", null, null, SupermarketSection.VegetablesFruit, false, null);
        var third = new OfferIngredient(10, "courgette", null, null, SupermarketSection.VegetablesFruit, false, null);
        Assert.Empty(Match(Row("Courgette"), Courgette, second, third));
    }

    [Fact]
    public void Match_ShortNameOnlyNamesWhenNoRealNameHasTheWords()
    {
        var butter = new OfferIngredient(11, "roomboter", null, "boter", SupermarketSection.DairyEggs, false, null);
        Assert.Equal([butter.Id], Match(Row("Boter", category: "zuivel-eieren"), butter));
    }

    [Fact]
    public void Match_LongestPhraseWins()
    {
        var redOnion = new OfferIngredient(12, "rode ui", "rode uien", null, SupermarketSection.VegetablesFruit, false, 80);
        var onion = new OfferIngredient(13, "ui", "uien", null, SupermarketSection.VegetablesFruit, false, 80);
        Assert.Equal([redOnion.Id], Match(Row("Rode ui"), redOnion, onion));
    }
}

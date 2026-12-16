using RSipe.Lib.Globalization;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;
using static RSipe.Lib.Tests.Shopping.ShoppingKit;

namespace RSipe.Lib.Tests.Shopping;

/// <summary>The whole packs a line needs, and how the line shows them.</summary>
public sealed class ShoppingPacksTests
{
    private static readonly IngredientName Butter = new(11, "roomboter", null, "butter", null);
    private static readonly IngredientName Egg = new(12, "ei", "eieren", "egg", "eggs");
    private static readonly IngredientName Flour = new(13, "bloem", null, "flour", null);
    private static readonly IngredientName Cream = new(14, "kookroom", null, "cream", null);

    private static readonly PackSize ButterPack = new(250, Unit.Gram);
    private static readonly PackSize EggBox = new(6, Unit.Piece);
    private static readonly PackSize FlourBag = new(1000, Unit.Gram);
    private static readonly PackSize CreamCarton = new(200, Unit.Millilitre);

    // One line of one recipe with these amounts of an ingredient, at the written servings.
    private static ShoppingLine LineFor(IngredientName ingredient, PackSize? pack, params (decimal? Amount, Unit Unit)[] amounts) =>
        Assert.Single(Sum([Recipe(1, "A", 4, 4, [.. amounts.Select(amount => Line(ingredient, amount.Amount, amount.Unit, pack: pack))])]).Lines);

    [Theory]
    [InlineData(1, 1)]
    [InlineData(250, 1)]
    [InlineData(300, 2)]
    [InlineData(500, 2)]
    [InlineData(501, 3)]
    public void Of_Grams_TakeTheWholePacksThatCoverThem(int grams, int packs)
    {
        var line = LineFor(Butter, ButterPack, (grams, Unit.Gram));

        Assert.Equal(new ShoppingPacks(packs, ButterPack), line.Packs);
        Assert.Equal($"{grams} g butter ({packs} × 250 g)", LineOf(line));
    }

    [Fact]
    public void Of_ATotalShownAs500_NeedsTwoPacks_NotThree()
    {
        // Scaling gives amounts such as 166.6667, and three of them are 500.0001.
        var line = LineFor(Butter, ButterPack, (166.6667m, Unit.Gram), (166.6667m, Unit.Gram), (166.6667m, Unit.Gram));

        Assert.Equal("500 g butter (2 × 250 g)", LineOf(line));
    }

    [Fact]
    public void Of_AScaledAmount_RoundsUpToWholePacks()
    {
        var result = Sum([Recipe(1, "A", 3, 1, Line(Butter, 1000, Unit.Gram, pack: ButterPack))]);

        var line = Assert.Single(result.Lines);
        Assert.Equal(new ShoppingPacks(2, ButterPack), line.Packs);
    }

    [Theory]
    [InlineData(1004, "1 kg flour (1 × 1 kg)")]
    [InlineData(1005, "1.01 kg flour (2 × 1 kg)")]
    [InlineData(1200, "1.2 kg flour (2 × 1 kg)")]
    public void Of_AKilogramTotal_CountsAsTheLineShowsIt(int grams, string expected)
    {
        Assert.Equal(expected, LineOf(LineFor(Flour, FlourBag, (grams, Unit.Gram))));
    }

    [Fact]
    public void Of_KilogramLines_CountToAPackInGrams()
    {
        var line = LineFor(Butter, ButterPack, (1, Unit.Kilogram), (100, Unit.Gram));

        Assert.Equal("1.1 kg butter (5 × 250 g)", LineOf(line));
    }

    [Theory]
    [InlineData(1, "1 egg (1 × 6)")]
    [InlineData(6, "6 eggs (1 × 6)")]
    [InlineData(7, "7 eggs (2 × 6)")]
    public void Of_APiecePack_CountsPiecesAndNoUnit(int eggs, string expected)
    {
        Assert.Equal(expected, LineOf(LineFor(Egg, EggBox, (eggs - 1, Unit.Piece), (1, Unit.None))));
    }

    [Fact]
    public void Of_OtherUnits_DoNotCountAndThePacksEndTheLine()
    {
        var line = LineFor(Cream, CreamCarton, (300, Unit.Millilitre), (1, Unit.Tablespoon));

        Assert.Equal(new ShoppingPacks(2, CreamCarton), line.Packs);
        Assert.Equal("300 ml cream + 1 tbsp (2 × 200 ml)", LineOf(line));
    }

    [Theory]
    [InlineData(Unit.Tablespoon)]
    [InlineData(Unit.Pinch)]
    [InlineData(Unit.Millilitre)]
    [InlineData(Unit.Piece)]
    public void Of_NoAmountInThePacksUnit_HasNoPacks(Unit unit)
    {
        Assert.Null(LineFor(Butter, ButterPack, (3, unit)).Packs);
    }

    [Fact]
    public void Of_ACountBesideAWeight_CountsPacksForTheWeightOnly()
    {
        var line = LineFor(Butter, ButterPack, (4, Unit.Piece), (300, Unit.Gram));

        Assert.Equal("4 butter + 300 g (2 × 250 g)", LineOf(line));
    }

    [Fact]
    public void Of_ALineWithNoAmount_HasNoPacks()
    {
        var line = LineFor(Butter, ButterPack, (null, Unit.None));

        Assert.Null(line.Packs);
        Assert.Equal("butter", LineOf(line));
    }

    [Fact]
    public void Of_NoPackSize_ReadsAsBefore()
    {
        var line = LineFor(Butter, null, (300, Unit.Gram));

        Assert.Null(line.Packs);
        Assert.Equal("300 g butter", LineOf(line));
    }

    [Fact]
    public void Of_TwoRecipes_GivePacksForTheSumAndNotPerRecipe()
    {
        var result = Sum([
            Recipe(1, "A", 4, 4, Line(Butter, 150, Unit.Gram, pack: ButterPack)),
            Recipe(2, "B", 4, 4, Line(Butter, 150, Unit.Gram, pack: ButterPack))]);

        var line = Assert.Single(result.Lines);
        Assert.Equal("300 g butter (2 × 250 g)", LineOf(line));
        var part = line.Parts[0];
        Assert.Equal("150 g butter", ShoppingLineText.Of(line.Ingredient, part.Amounts, "en", AmountIn(AppCultures.English())));
    }

    [Fact]
    public void Of_AStapleMovedOntoTheList_GetsPacksToo()
    {
        var recipes = new[] { Recipe(1, "A", 4, 4, Line(Butter, 300, Unit.Gram, SupermarketSection.DairyEggs, staple: true, pack: ButterPack)) };

        var moved = Assert.Single(Sum(recipes, Butter.Id).Lines);

        Assert.Equal("300 g butter (2 × 250 g)", LineOf(moved));
    }

    [Fact]
    public void Export_ShowsThePacksInBothLanguages()
    {
        var result = Sum([Recipe(1, "A", 4, 4,
            Line(Egg, 7, Unit.Piece, SupermarketSection.DairyEggs, pack: EggBox),
            Line(Flour, 1.2m, Unit.Kilogram, SupermarketSection.Baking, pack: FlourBag))]);

        Assert.Equal("7 eggs (2 × 6)\n1.2 kg flour (2 × 1 kg)", ShoppingLineText.Export(result.Lines, "en", AmountIn(AppCultures.English())));
        Assert.Equal("7 eieren (2 × 6)\n1,2 kg bloem (2 × 1 kg)", ShoppingLineText.Export(result.Lines, "nl", AmountIn(AppCultures.Dutch())));
    }
}

using RSipe.Lib.AtHome;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;

namespace RSipe.Lib.Tests.Shopping;

/// <summary>What is left to buy after what is at home (R8, R9 of the At home feature).</summary>
public sealed class AtHomeSubtractTests
{
    // Salmon fillet: 125 g a piece, as the catalogue seed has it.
    private static readonly IngredientName Salmon = new(1, "zalmfilet", null, "salmon fillet", null,
        Nutrition: new IngredientNutrition(208, 20, 0, 13, GramsPerPiece: 125));

    // A liquid: a cup weighs 236.6 g, so a ml weighs 1 g.
    private static readonly IngredientName Milk = new(2, "melk", null, "milk", null,
        Nutrition: new IngredientNutrition(47, 3.4m, 4.8m, 1, GramsPerCup: 237));

    // No nutrition data: amounts in different units cannot be compared.
    private static readonly IngredientName Onion = new(3, "ui", null, "onion", null);

    private static AtHomeItem Row(IngredientName ingredient, int count, int? amount, Unit? unit) =>
        new(1, ingredient, null, count, amount is { } value && unit is { } packUnit ? new PackSize(value, packUnit) : null, false);

    private static Dictionary<Unit, decimal> Need(decimal amount, Unit unit) => new() { [unit] = amount };

    [Fact]
    public void Of_SameUnit_SubtractsWhatIsAtHome()
    {
        var result = AtHomeSubtract.Of(Need(1000, Unit.Gram), Salmon, [Row(Salmon, 3, 250, Unit.Gram)]);

        Assert.False(result.Covered);
        Assert.Equal(250, result.Net[Unit.Gram]);
        Assert.Equal([new ShoppingAmount(750, Unit.Gram)], result.AtHome);
    }

    [Fact]
    public void Of_EnoughAtHome_CountsAsEnough()
    {
        var result = AtHomeSubtract.Of(Need(500, Unit.Gram), Salmon, [Row(Salmon, 3, 250, Unit.Gram)]);

        Assert.True(result.Covered);
        Assert.Empty(result.Net);
    }

    [Fact]
    public void Of_PiecesNeeded_GramsAtHome_ComparesThroughTheGramsPerPiece()
    {
        // 4 pieces are 500 g; 750 g at home covers them.
        Assert.True(AtHomeSubtract.Of(Need(4, Unit.Piece), Salmon, [Row(Salmon, 3, 250, Unit.Gram)]).Covered);

        // 8 pieces are 1000 g; 750 g at home leaves 250 g, a quarter: 2 pieces.
        var result = AtHomeSubtract.Of(Need(8, Unit.Piece), Salmon, [Row(Salmon, 3, 250, Unit.Gram)]);
        Assert.False(result.Covered);
        Assert.Equal(2, result.Net[Unit.Piece]);
    }

    [Fact]
    public void Of_GramsNeeded_PiecesAtHome_ComparesThroughTheGramsPerPiece()
    {
        // Two pieces at home are 250 g; 1000 g needed leaves 750 g.
        var result = AtHomeSubtract.Of(Need(1000, Unit.Gram), Salmon, [Row(Salmon, 2, 1, Unit.Piece)]);

        Assert.False(result.Covered);
        Assert.Equal(750, result.Net[Unit.Gram]);
    }

    [Fact]
    public void Of_MillilitresNeeded_GramsAtHome_ComparesThroughTheCup()
    {
        var result = AtHomeSubtract.Of(Need(500, Unit.Millilitre), Milk, [Row(Milk, 1, 250, Unit.Gram)]);

        Assert.False(result.Covered);
        Assert.Equal(250m, result.Net[Unit.Millilitre], 0);
    }

    [Fact]
    public void Of_DifferentUnitsWithoutConversionData_CountsAsEnough()
    {
        var result = AtHomeSubtract.Of(Need(4, Unit.Piece), Onion, [Row(Onion, 1, 500, Unit.Gram)]);

        Assert.True(result.Covered);
    }

    [Fact]
    public void Of_AnItemWithoutAnAmount_CountsAsEnough()
    {
        var result = AtHomeSubtract.Of(Need(500, Unit.Gram), Salmon, [Row(Salmon, 1, null, null)]);

        Assert.True(result.Covered);
    }

    [Fact]
    public void Of_ANoAmountRowBesideOthers_GivesTheSameAmountInAnyOrder()
    {
        var withAmount = Row(Salmon, 3, 250, Unit.Gram);
        var withoutAmount = Row(Salmon, 1, null, null);

        foreach (var rows in new[] { new[] { withoutAmount, withAmount }, new[] { withAmount, withoutAmount } })
        {
            var result = AtHomeSubtract.Of(Need(1000, Unit.Gram), Salmon, rows);

            Assert.True(result.Covered);
            Assert.Equal([new ShoppingAmount(750, Unit.Gram)], result.AtHome);
        }
    }

    [Fact]
    public void Of_TheRecipeGivesNoAmount_CountsAsEnough()
    {
        var result = AtHomeSubtract.Of(new Dictionary<Unit, decimal>(), Salmon, [Row(Salmon, 1, 250, Unit.Gram)]);

        Assert.True(result.Covered);
    }

    [Fact]
    public void Of_TwoRowsAtHome_AddUp()
    {
        var result = AtHomeSubtract.Of(Need(1000, Unit.Gram), Salmon, [Row(Salmon, 1, 250, Unit.Gram), Row(Salmon, 1, 250, Unit.Gram)]);

        Assert.False(result.Covered);
        Assert.Equal(500, result.Net[Unit.Gram]);
        Assert.Equal([new ShoppingAmount(500, Unit.Gram)], result.AtHome);
    }

    [Fact]
    public void Of_NothingAtHome_LeavesTheNeed()
    {
        var result = AtHomeSubtract.Of(Need(1000, Unit.Gram), Salmon, []);

        Assert.False(result.Covered);
        Assert.Equal(1000, result.Net[Unit.Gram]);
        Assert.Empty(result.AtHome);
    }
}

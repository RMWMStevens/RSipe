using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class ScalingTests
{
    [Theory]
    [InlineData(150, Unit.Gram, 4, 6, 225)]
    [InlineData(600, Unit.Gram, 4, 6, 900)]
    [InlineData(7, Unit.Gram, 4, 6, 11)]
    [InlineData(6, Unit.Gram, 4, 6, 9)]
    [InlineData(5, Unit.Gram, 4, 7, 9)]
    [InlineData(3, Unit.Gram, 4, 5, 4)]
    [InlineData(50, Unit.Millilitre, 4, 6, 75)]
    [InlineData(1.2, Unit.Kilogram, 4, 6, 1.8)]
    [InlineData(0.33, Unit.Litre, 4, 6, 0.5)]
    [InlineData(3, Unit.Tablespoon, 4, 6, 4.5)]
    [InlineData(1, Unit.Teaspoon, 4, 6, 1.5)]
    [InlineData(1, Unit.Piece, 4, 6, 1.5)]
    [InlineData(1, Unit.Piece, 3, 4, 1.25)]
    [InlineData(2, Unit.Pinch, 4, 5, 2.5)]
    public void Scale_RoundsToTheUnitsStep(double amount, Unit unit, int from, int to, double expected)
    {
        Assert.Equal((decimal)expected, Scaling.Scale((decimal)amount, unit, from, YieldUnit.People, to));
    }

    [Fact]
    public void Scale_AmountsFrom24To36_RoundPerUnit()
    {
        Assert.Equal(375m, Scaling.Scale(250m, Unit.Gram, 24, YieldUnit.People, 36));
        Assert.Equal(3m, Scaling.Scale(2m, Unit.Piece, 24, YieldUnit.People, 36));
    }

    [Fact]
    public void Scale_GramsAboveHundred_RoundToFive()
    {
        Assert.Equal(105m, Scaling.Scale(70m, Unit.Gram, 2, YieldUnit.People, 3));
        Assert.Equal(100m, Scaling.Scale(67m, Unit.Gram, 2, YieldUnit.People, 3));
    }

    [Theory]
    [InlineData(0.1, Unit.Gram, 0.5)]
    [InlineData(0.01, Unit.Kilogram, 0.05)]
    [InlineData(0.1, Unit.Teaspoon, 0.25)]
    [InlineData(0.1, Unit.Piece, 0.25)]
    public void Scale_SmallAmount_NeverRoundsToZero(double amount, Unit unit, double expected)
    {
        Assert.Equal((decimal)expected, Scaling.Scale((decimal)amount, unit, 10, YieldUnit.People, 1));
    }

    [Fact]
    public void Scale_SameYield_KeepsAuthorsAmount()
    {
        Assert.Equal(1.33m, Scaling.Scale(1.33m, Unit.Tablespoon, 4, YieldUnit.People, 4));
    }

    [Fact]
    public void Scale_LineNotToScale_KeepsAmount()
    {
        var pinch = new RecipeIngredientLine(1m, Unit.Pinch, new IngredientName(1, "zout", null, "salt", null), null, null, DontScale: true);

        Assert.Equal(1m, Scaling.Scale(pinch, 4, YieldUnit.People, 8));
    }

    [Fact]
    public void Scale_LineWithoutAmount_StaysWithout()
    {
        var toTaste = new RecipeIngredientLine(null, Unit.None, new IngredientName(1, "zout", null, "salt", null), null, "to taste", false);

        Assert.Null(Scaling.Scale(toTaste, 4, YieldUnit.People, 8));
    }

    [Theory]
    [InlineData(113, Unit.Gram, 2, 226)]
    [InlineData(8, Unit.Gram, 3, 24)]
    [InlineData(1.5, Unit.Tablespoon, 2, 3)]
    [InlineData(0.25, Unit.Teaspoon, 3, 0.75)]
    [InlineData(250, Unit.Gram, 4, 1000)]
    public void Scale_WholeBatchesOfAPiecesRecipe_AreExact(double amount, Unit unit, int batches, double expected)
    {
        Assert.Equal((decimal)expected, Scaling.Scale((decimal)amount, unit, 25, YieldUnit.Pieces, 25m * batches));
    }

    [Fact]
    public void Scale_HalfABatch_RoundsPerUnit()
    {
        Assert.Equal(4m, Scaling.Scale(8m, Unit.Gram, 25, YieldUnit.Pieces, 12.5m));
        Assert.Equal(0.5m, Scaling.Scale(1m, Unit.Piece, 25, YieldUnit.Pieces, 12.5m));
        Assert.Equal(0.25m, Scaling.Scale(0.25m, Unit.Teaspoon, 25, YieldUnit.Pieces, 12.5m));
        Assert.Equal(57m, Scaling.Scale(113m, Unit.Gram, 25, YieldUnit.Pieces, 12.5m));
    }

    [Fact]
    public void Scale_PeopleRecipeAtWholeMultiple_StillRounds()
    {
        Assert.Equal(225m, Scaling.Scale(113m, Unit.Gram, 4, YieldUnit.People, 8m));
        Assert.Equal(225m, Scaling.Scale(150m, Unit.Gram, 4, YieldUnit.People, 6m));
    }

    [Fact]
    public void Scale_LineInABatchRecipe_ScalesExactlyUnlessItDoesNotScale()
    {
        var butter = new RecipeIngredientLine(113m, Unit.Gram, new IngredientName(1, "boter", null, "butter", null), null, null, false);
        var salt = new RecipeIngredientLine(1m, Unit.Pinch, new IngredientName(2, "zout", null, "salt", null), null, null, DontScale: true);

        Assert.Equal(226m, Scaling.Scale(butter, 25, YieldUnit.Pieces, 50m));
        Assert.Equal(1m, Scaling.Scale(salt, 25, YieldUnit.Pieces, 50m));
    }

    [Fact]
    public void Scale_YieldBelowOne_Throws()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => Scaling.Scale(1m, Unit.Gram, 0, YieldUnit.People, 4));
    }
}

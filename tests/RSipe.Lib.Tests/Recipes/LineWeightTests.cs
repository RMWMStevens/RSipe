using RSipe.Lib.Recipes;
using static RSipe.Lib.Tests.Recipes.NutritionKit;

namespace RSipe.Lib.Tests.Recipes;

public sealed class LineWeightTests
{
    [Theory]
    [InlineData(250, Unit.Gram, 250)]
    [InlineData(0.5, Unit.Kilogram, 500)]
    public void Grams_WeightUnits_AreTheAmountInGrams(double amount, Unit unit, double expected)
    {
        Assert.Equal((decimal)expected, LineWeight.Grams(Line((decimal)amount, unit, Flour)));
    }

    [Theory]
    [InlineData(200, Unit.Millilitre, 200)]
    [InlineData(1, Unit.Litre, 1000)]
    [InlineData(2, Unit.Tablespoon, 30)]
    [InlineData(3, Unit.Teaspoon, 15)]
    public void Grams_VolumeUnitsOfAnIngredientWithNoGramsPerCup_WeighAsWater(double amount, Unit unit, double expected)
    {
        Assert.Equal((decimal)expected, LineWeight.Grams(Line((decimal)amount, unit, Oil)));
    }

    [Fact]
    public void Grams_VolumeOfAnIngredientWithGramsPerCup_UsesItsDensity()
    {
        // 1 tbsp is 15 ml; a cup of honey weighs 340 g and holds 236.6 ml.
        var grams = LineWeight.Grams(Line(1m, Unit.Tablespoon, Honey));

        Assert.Equal(21.555m, Math.Round(grams!.Value, 3));
    }

    [Fact]
    public void Grams_APinch_IsHalfAGramWhateverTheIngredient()
    {
        Assert.Equal(1m, LineWeight.Grams(Line(2m, Unit.Pinch, Oil)));
    }

    [Theory]
    [InlineData(Unit.Piece)]
    [InlineData(Unit.None)]
    public void Grams_CountUnits_UseTheGramsPerPiece(Unit unit)
    {
        Assert.Equal(150m, LineWeight.Grams(Line(3m, unit, Egg)));
    }

    [Fact]
    public void Grams_CountUnitWithNoGramsPerPiece_IsNull()
    {
        Assert.Null(LineWeight.Grams(Line(1m, Unit.Piece, Lemon)));
        Assert.Null(LineWeight.Grams(Line(1m, Unit.None, Lemon)));
    }

    [Fact]
    public void Grams_NoAmountOrZero_IsNull()
    {
        Assert.Null(LineWeight.Grams(Line(null, Unit.Gram, Flour)));
        Assert.Null(LineWeight.Grams(Line(0m, Unit.Gram, Flour)));
    }

    [Fact]
    public void Grams_IngredientWithNoNutritionData_IsNull()
    {
        Assert.Null(LineWeight.Grams(Line(100m, Unit.Gram, Dragon)));
    }
}

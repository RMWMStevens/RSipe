using RSipe.Lib.Import;

namespace RSipe.Lib.Tests.Import;

public sealed class UkUnitsTests
{
    [Fact]
    public void Factors_AreTheWeightsAndMeasuresAct1985Ones()
    {
        Assert.Equal(568.26125m, UkUnits.MillilitresPerPint);
        Assert.Equal(2 * 568.26125m, UkUnits.MillilitresPerQuart);
        Assert.Equal(4546.09m, UkUnits.MillilitresPerGallon);
        Assert.Equal(28.4130625m, UkUnits.MillilitresPerFluidOunce);
    }

    [Theory]
    [InlineData(UsUnit.Pint, 1, 570)]
    [InlineData(UsUnit.Pint, 1.25, 710)]
    [InlineData(UsUnit.Quart, 1, 1135)]
    [InlineData(UsUnit.Gallon, 1, 4545)]
    [InlineData(UsUnit.FluidOunce, 4, 115)]
    [InlineData(UsUnit.FluidOunce, 1, 28)]
    public void Of_UnitWithAUkTwin_GivesMillilitresRoundedAsScalingRounds(UsUnit us, double amount, double expected)
    {
        Assert.Equal(new UkValue(us, (decimal)expected), UkUnits.Of((decimal)amount, us));
    }

    [Theory]
    [InlineData(UsUnit.Cup)]
    [InlineData(UsUnit.Ounce)]
    [InlineData(UsUnit.Pound)]
    [InlineData(UsUnit.StickOfButter)]
    [InlineData(UsUnit.None)]
    public void Of_UnitWithoutAUkTwin_GivesNothing(UsUnit us)
    {
        Assert.Null(UkUnits.Of(1m, us));
    }
}

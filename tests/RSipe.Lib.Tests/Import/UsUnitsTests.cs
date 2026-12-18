using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Import;

public sealed class UsUnitsTests
{
    [Fact]
    public void Factors_AreTheDefinedUsCustomaryOnes()
    {
        Assert.Equal(453.59237m, UsUnits.GramsPerPound);
        Assert.Equal(29.5735295625m, UsUnits.MillilitresPerFluidOunce);
        Assert.Equal(8 * 29.5735295625m, UsUnits.MillilitresPerCup);
        Assert.Equal(28.349523125m, UsUnits.GramsPerOunce);
    }

    [Theory]
    [InlineData(UsUnit.Cup, 1, null, 235, Unit.Millilitre)]
    [InlineData(UsUnit.Cup, 1, 120, 120, Unit.Gram)]
    [InlineData(UsUnit.Cup, 0.25, 120, 30, Unit.Gram)]
    [InlineData(UsUnit.Cup, 0.25, null, 59, Unit.Millilitre)]
    [InlineData(UsUnit.FluidOunce, 1, null, 30, Unit.Millilitre)]
    [InlineData(UsUnit.Ounce, 1, null, 28, Unit.Gram)]
    [InlineData(UsUnit.Ounce, 16, null, 455, Unit.Gram)]
    [InlineData(UsUnit.Pound, 2, null, 905, Unit.Gram)]
    [InlineData(UsUnit.StickOfButter, 1, null, 115, Unit.Gram)]
    [InlineData(UsUnit.Pint, 1, null, 475, Unit.Millilitre)]
    [InlineData(UsUnit.Quart, 1, null, 945, Unit.Millilitre)]
    [InlineData(UsUnit.Gallon, 1, null, 3785, Unit.Millilitre)]
    public void ToMetric_RoundsAsScalingRoundsTheUnit(UsUnit us, double amount, int? gramsPerCup, double expected, Unit unit)
    {
        var (metric, metricUnit) = UsUnits.ToMetric((decimal)amount, us, gramsPerCup);

        Assert.Equal((decimal)expected, metric);
        Assert.Equal(unit, metricUnit);
    }

    [Fact]
    public void ToMetric_RefusesAUnitThatIsNotUs()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => UsUnits.ToMetric(1m, UsUnit.None, null));
    }
}

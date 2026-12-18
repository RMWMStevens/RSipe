using System.Globalization;
using RSipe.Lib.Globalization;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class NutritionTextTests
{
    private static readonly CultureInfo English = AppCultures.English();
    private static readonly CultureInfo Dutch = AppCultures.Dutch();

    [Theory]
    [InlineData(538.6, "539")]
    [InlineData(0.4, "0")]
    [InlineData(1204.5, "1205")]
    public void Kcal_IsWhole(double kcal, string expected)
    {
        Assert.Equal(expected, NutritionText.Kcal((decimal)kcal, English));
    }

    [Theory]
    [InlineData(12.4, "12")]
    [InlineData(9.96, "10")]
    [InlineData(9.6, "9.6")]
    [InlineData(9.94, "9.9")]
    [InlineData(3.26, "3.3")]
    [InlineData(0.04, "0")]
    [InlineData(0.0, "0")]
    public void Grams_AreWholeFromTenAndTenthsBelow(double grams, string expected)
    {
        Assert.Equal(expected, NutritionText.Grams((decimal)grams, English));
    }

    [Fact]
    public void Grams_InDutch_UseTheComma()
    {
        Assert.Equal("3,3", NutritionText.Grams(3.26m, Dutch));
    }
}

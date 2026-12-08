using RSipe.Lib.Globalization;
using RSipe.Lib.Recipes;

namespace RSipe.Lib.Tests.Recipes;

public sealed class AmountTextTests
{
    [Theory]
    [InlineData(4.5, Unit.Tablespoon, "4½")]
    [InlineData(0.25, Unit.Teaspoon, "¼")]
    [InlineData(1.75, Unit.Piece, "1¾")]
    [InlineData(2, Unit.Piece, "2")]
    [InlineData(1.33, Unit.Tablespoon, "1,33")]
    [InlineData(225, Unit.Gram, "225")]
    [InlineData(10.5, Unit.Gram, "10,5")]
    [InlineData(0.05, Unit.Kilogram, "0,05")]
    [InlineData(1.5, Unit.Litre, "1,5")]
    [InlineData(1.239, Unit.Gram, "1,24")]
    public void Format_Dutch(double amount, Unit unit, string expected)
    {
        Assert.Equal(expected, AmountText.Format((decimal)amount, unit, AppCultures.Dutch()));
    }

    [Theory]
    [InlineData(1.5, Unit.Litre, "1.5")]
    [InlineData(0.5, Unit.Pinch, "½")]
    [InlineData(1000, Unit.Gram, "1000")]
    public void Format_English(double amount, Unit unit, string expected)
    {
        Assert.Equal(expected, AmountText.Format((decimal)amount, unit, AppCultures.English()));
    }

    [Theory]
    [InlineData("1,5", 1.5)]
    [InlineData("1.5", 1.5)]
    [InlineData(" 250 ", 250)]
    [InlineData("½", 0.5)]
    [InlineData("1½", 1.5)]
    [InlineData("1 ½", 1.5)]
    [InlineData("1/4", 0.25)]
    [InlineData("1 3/4", 1.75)]
    [InlineData("0,05", 0.05)]
    public void TryParse_ReadsWhatCooksType(string text, double expected)
    {
        Assert.True(AmountText.TryParse(text, out var amount));
        Assert.Equal((decimal)expected, amount);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("  ")]
    [InlineData("abc")]
    [InlineData("1/0")]
    [InlineData("1,000.5")]
    [InlineData("-2")]
    [InlineData("1 2")]
    [InlineData("1 2 3")]
    public void TryParse_RejectsOtherText(string? text)
    {
        Assert.False(AmountText.TryParse(text, out _));
    }
}

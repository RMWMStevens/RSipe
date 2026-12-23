using System.Globalization;
using RSipe.Lib.Globalization;

namespace RSipe.Lib.Tests.Globalization;

// This test project runs without culture data, as the Blazor client does (see its project file),
// so these tests show what a phone gets.
public sealed class AppCulturesTests
{
    private static readonly DateTime Evening = new(2026, 12, 7, 16, 5, 0);

    [Theory]
    [InlineData("nl", "nl")]
    [InlineData("nl-NL", "nl")]
    [InlineData("NL-be", "nl")]
    [InlineData("en-US", "en")]
    [InlineData("de-DE", "en")]
    [InlineData("", "en")]
    [InlineData(null, "en")]
    public void For_Language_ReturnsDutchOnlyForDutch(string? language, string expected)
    {
        var culture = AppCultures.For(language);

        Assert.Equal(expected, culture.Name);
    }

    [Fact]
    public void Dutch_FormatsNumbersWithCommaAndPoint()
    {
        var culture = AppCultures.Dutch();

        Assert.Equal("1,5", 1.5.ToString(culture));
        Assert.Equal("1.234,5", 1234.5.ToString("N1", culture));
        Assert.Equal("12,5 %", 0.125.ToString("P1", culture));
    }

    [Fact]
    public void Dutch_FormatsDatesAndTimes()
    {
        var culture = AppCultures.Dutch();

        Assert.Equal("maandag 7 december 2026", Evening.ToString("D", culture));
        Assert.Equal("7-12-2026 16:05", Evening.ToString("g", culture));
        Assert.Equal("7 mrt", new DateTime(2026, 3, 7).ToString("d MMM", culture));
        Assert.Equal(DayOfWeek.Monday, culture.DateTimeFormat.FirstDayOfWeek);
    }

    [Fact]
    public void English_FormatsAsInTheUnitedKingdom()
    {
        var culture = AppCultures.English();

        Assert.Equal("1.5", 1.5.ToString(culture));
        Assert.Equal("Monday, 7 December 2026", Evening.ToString("D", culture));
        Assert.Equal("07/12/2026 16:05", Evening.ToString("g", culture));
        Assert.Equal(DayOfWeek.Monday, culture.DateTimeFormat.FirstDayOfWeek);
    }

    [Fact]
    public void Money_English_ReadsEuroDirectlyBeforeTheNumber()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = AppCultures.English();

            Assert.Equal("€2.10", AppCultures.Money(2.10m));
            Assert.Equal("€1,234.50", AppCultures.Money(1234.5m));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    [Fact]
    public void Money_Dutch_ReadsEuroSpaceAndComma()
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = AppCultures.Dutch();

            Assert.Equal("€ 2,10", AppCultures.Money(2.10m));
            Assert.Equal("€ 1.234,50", AppCultures.Money(1234.5m));
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }
}

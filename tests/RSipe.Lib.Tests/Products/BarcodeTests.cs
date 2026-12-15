using RSipe.Lib.Products;

namespace RSipe.Lib.Tests.Products;

public sealed class BarcodeTests
{
    [Theory]
    [InlineData("4006381333931", "4006381333931")] // EAN-13
    [InlineData("  4006381333931 ", "4006381333931")]
    [InlineData("036000291452", "0036000291452")] // UPC-A gets the 13-digit form
    [InlineData("96385074", "96385074")] // EAN-8
    [InlineData("04252614", "0042100005264")] // UPC-E, expanded to its UPC-A
    public void TryNormalize_ValidCode_GivesTheStoredForm(string text, string expected)
    {
        Assert.True(Barcode.TryNormalize(text, out var barcode));
        Assert.Equal(expected, barcode);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("4006381333932")] // wrong check digit
    [InlineData("036000291453")]
    [InlineData("96385075")]
    [InlineData("40063813339")] // 11 digits
    [InlineData("400638133393")] // 12 digits, wrong check
    [InlineData("40063813339311")] // 14 digits
    [InlineData("4006381333a31")]
    [InlineData("4006 381333931")]
    [InlineData("٤٠٠٦٣٨١٣٣٣٩٣١")] // digits of another script
    public void TryNormalize_BadCode_IsRefused(string? text)
    {
        Assert.False(Barcode.TryNormalize(text, out var barcode));
        Assert.Equal("", barcode);
    }

    [Fact]
    public void TryNormalize_AnEightDigitCodeThatIsAnEan8_IsNotReadAsAUpcE()
    {
        // 96385074 is a valid EAN-8. A UPC-E starts with 0 or 1 and would expand to something else.
        Assert.True(Barcode.TryNormalize("96385074", out var barcode));
        Assert.Equal("96385074", barcode);
    }

    [Theory]
    [InlineData("24252615")] // number system 2: not a UPC-E
    public void TryNormalize_UpcEWithAnotherNumberSystem_IsRefused(string text) =>
        Assert.False(Barcode.TryNormalize(text, out _));

    // One UPC-E for each way its six digits are spread over the UPC-A (the sixth digit decides).
    [Theory]
    [InlineData("01234505", "0012000003455")] // sixth digit 0, 1 or 2
    [InlineData("01234531", "0012300000451")] // 3
    [InlineData("01234543", "0012340000053")] // 4
    public void TryNormalize_UpcE_IsExpandedToItsUpcA(string upcE, string expected)
    {
        Assert.True(Barcode.TryNormalize(upcE, out var barcode));
        Assert.Equal(expected, barcode);
    }

    // A UPC-E whose sixth digit is 5 to 9 is always a valid EAN-8 too, so it stays an EAN-8: the scanner script expands a UPC-E before it sends it.
    [Fact]
    public void TryNormalize_UpcEEndingInFiveToNine_StaysAnEan8()
    {
        Assert.True(Barcode.TryNormalize("01234565", out var barcode));
        Assert.Equal("01234565", barcode);
    }

    [Fact]
    public void ProductRules_Minutes_AreOneToSixHundred()
    {
        Assert.False(ProductRules.IsValidMinutes(0));
        Assert.True(ProductRules.IsValidMinutes(1));
        Assert.True(ProductRules.IsValidMinutes(600));
        Assert.False(ProductRules.IsValidMinutes(601));
    }
}

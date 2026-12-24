using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the week page's offer line markup (docs/features/offers.md, R19/R20). The client has no component
/// tests, so the markup is read as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class WeekPageMarkupTests
{
    private static readonly string Page = File.ReadAllText(Path.Combine(Repository.Root(), "src", "RSipe.Client", "Pages", "WeekPage.razor"));

    [Fact]
    public void OfferLine_StandsAboveTheDayCards()
    {
        var line = Page.IndexOf("class=\"notice offer-week\"", StringComparison.Ordinal);
        var cards = Page.IndexOf("class=\"day-cards\"", StringComparison.Ordinal);
        Assert.True(line >= 0, "The offer line is not in the page.");
        Assert.True(cards >= 0, "The day cards are not in the page.");
        Assert.True(line < cards, "The offer line must stand above the day cards.");
    }

    [Fact]
    public void OfferLine_HasTheCreditLink()
    {
        Assert.Contains("OfferText[\"CreditLink\"]", Page, StringComparison.Ordinal);
        Assert.Contains("https://www.prijsprofeet.nl", Page, StringComparison.Ordinal);
    }

    [Fact]
    public void OfferLine_HasNoPriceAndNoProduct()
    {
        var start = Page.IndexOf("class=\"notice offer-week\"", StringComparison.Ordinal);
        var end = Page.IndexOf("</div>", start, StringComparison.Ordinal);
        var block = Page.Substring(start, end - start);
        Assert.DoesNotContain("€", block, StringComparison.Ordinal);
        Assert.DoesNotContain("Price", block, StringComparison.Ordinal);
        Assert.DoesNotContain("Product", block, StringComparison.Ordinal);
    }

    // The line's text comes from the resources, not the markup, so the texts themselves are read here.
    [Fact]
    public void OfferLineTexts_HoldNoPriceInEitherLanguage()
    {
        foreach (var file in new[] { "OffersStrings.resx", "OffersStrings.nl.resx" })
        {
            var texts = ResourceTexts.Read(file);
            foreach (var key in new[] { "WeekLineBestDay", "WeekLineTooLate", "WeekLineNoDays" })
            {
                Assert.DoesNotContain("€", texts[key], StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void OfferLine_OnlyOnTheWeekThatHoldsToday()
    {
        Assert.Contains("if (_shift == 0)", Page, StringComparison.Ordinal);
    }
}

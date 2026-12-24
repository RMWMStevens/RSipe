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

    // Notes and ready-to-eat items stay out of everything that reads the meals: the shopping button, "For tomorrow" and
    // the freshness warnings.
    [Fact]
    public void DayEntries_ReachTheDayCardsAlone_AndAFailedReadHasALineAndTryAgain()
    {
        Assert.Contains("if (_cooked.Any(meal => meal.Day <= lastDay))", Page, StringComparison.Ordinal);
        Assert.Contains("WeekThaw.ForDay(_meals, _weekRecipes", Page, StringComparison.Ordinal);
        Assert.Contains("WeekShopping.AddTo(Shopping.Set, _cooked", Page, StringComparison.Ordinal);
        var start = Page.IndexOf("@if (_entriesFailed)", StringComparison.Ordinal);
        var block = Page.Substring(start, Page.IndexOf("class=\"day-cards\"", StringComparison.Ordinal) - start);
        Assert.Contains("Words[\"EntriesFailed\"]", block, StringComparison.Ordinal);
        Assert.Contains("@onclick=\"ReadEntriesAsync\"", block, StringComparison.Ordinal);
        // The meals show without the entries: only their own read decides that.
        Assert.Contains("if (meals.Value is null || days.Value is null)", Page, StringComparison.Ordinal);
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

    // The offers call runs next to the meal read and is not awaited: a caller's message and focus never wait for it.
    [Fact]
    public void OfferLineCall_NotAwaited()
    {
        Assert.Contains("_ = ReadOfferLineAsync(", Page, StringComparison.Ordinal);
        Assert.DoesNotContain("await ReadOfferLineAsync(", Page, StringComparison.Ordinal);
    }

    // The end date clears on a new plan or week only, so a quiet re-read keeps the line until the new answer arrives.
    [Fact]
    public void OfferLineEndDate_ClearsInLoadMealsAsyncOnly()
    {
        var loadMeals = Page[Page.IndexOf("private async Task LoadMealsAsync(", StringComparison.Ordinal)..];
        var readMeals = Page[Page.IndexOf("private async Task ReadMealsAsync(", StringComparison.Ordinal)..];

        Assert.Contains("_offersEndOn = null;", loadMeals, StringComparison.Ordinal);
        Assert.DoesNotContain("_offersEndOn = null;", readMeals, StringComparison.Ordinal);
    }

    // A quiet re-read past midnight keeps the old end date until the new answer: no line while that date is before today.
    [Fact]
    public void OfferLine_EndDateBeforeToday_NoLine()
    {
        Assert.Contains("endsOn < _today", Page, StringComparison.Ordinal);
    }
}

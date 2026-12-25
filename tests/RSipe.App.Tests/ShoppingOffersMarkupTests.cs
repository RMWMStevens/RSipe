using RSipe.App.Tests.Support;
using RSipe.Client.Services;

namespace RSipe.App.Tests;

/// <summary>
/// The store names of the shopping list: the name on a line, the offer behind a tap, the credit link and the
/// switch "Group by store". The client has no component tests, so the markup is read as text.
/// </summary>
public sealed class ShoppingOffersMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Read(string relative) => File.ReadAllText(Path.Combine(Client, relative.Replace('/', Path.DirectorySeparatorChar)));

    [Fact]
    public void Switch_IsOffUntilTurnedOn_AndKeptOnTheDevice()
    {
        var storage = new FakeStorage();
        Assert.False(new GroupByStoreChoice(storage).Grouped);

        new GroupByStoreChoice(storage).Grouped = true;
        Assert.True(new GroupByStoreChoice(storage).Grouped);

        new GroupByStoreChoice(storage).Grouped = false;
        Assert.False(new GroupByStoreChoice(storage).Grouped);
    }

    [Fact]
    public void Line_EndsInTheStore_WithNoDateOrPrice()
    {
        var page = Read("Pages/ShoppingPage.razor");
        var summary = page[page.IndexOf("<summary>", StringComparison.Ordinal)..page.IndexOf("</summary>", StringComparison.Ordinal)];

        Assert.Contains("@ShoppingLineText.StoreSeparator<b>@offer.ChainName</b>", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("Price", summary, StringComparison.Ordinal);
        Assert.DoesNotContain("LastDay", summary, StringComparison.Ordinal);
    }

    [Fact]
    public void OpenedLine_ShowsTheProductAndPrices_WithoutTheLastDay()
    {
        var page = Read("Pages/ShoppingPage.razor");

        Assert.Contains("@offer.ProductName", page, StringComparison.Ordinal);
        Assert.Contains("AppCultures.Money(offer.NormalPrice)", page, StringComparison.Ordinal);
        Assert.Contains("RecipeText.DealText(OffersTexts, offer)", page, StringComparison.Ordinal);
        Assert.DoesNotContain("offer.LastDay", page, StringComparison.Ordinal);
    }

    [Fact]
    public void CreditLinkAndSwitch_ShowOnlyWithANameOnTheScreen()
    {
        var page = Read("Pages/ShoppingPage.razor");

        var buy = page.IndexOf("shopping-buy-title", StringComparison.Ordinal);
        var credit = page.IndexOf("class=\"offer-source\"", StringComparison.Ordinal);
        Assert.True(buy > 0 && credit > buy, "The credit link stands under To buy.");
        Assert.Matches(@"@if \(HasStoreNames\)\s*\{\s*<a class=""offer-source"" href=""https://www.prijsprofeet.nl""", page);
        Assert.Matches(@"@if \(HasStoreNames\)\s*\{\s*<label class=""share-switch shopping-by-store"">", page);
        Assert.True(
            page.IndexOf("shopping-by-store", StringComparison.Ordinal) < page.IndexOf("share-buttons shopping-export", StringComparison.Ordinal),
            "The switch stands above Share and Copy.");
    }

    [Fact]
    public void Names_AreNotAwaited_AndAnOlderAnswerIsDropped()
    {
        var code = Read("Pages/ShoppingPage.Offers.cs");

        Assert.Contains("_ = ReadOffersAsync(request, question);", code, StringComparison.Ordinal);
        Assert.Contains("if (question != _question)", code, StringComparison.Ordinal);
    }

    [Fact]
    public void Export_IsGroupedOnlyWithTheSwitchOnAndANameOnTheScreen()
    {
        var page = Read("Pages/ShoppingPage.razor");

        Assert.Contains("ByStore.Grouped && HasStoreNames", page, StringComparison.Ordinal);
    }
}

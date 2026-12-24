using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The markup of the At home feature (R1, R11, R12, R25): the card on the week plan, the button on the shopping
/// list, the gate of the page, the ready-to-eat heading and the covered section. The client has no component
/// tests, so the markup is read as text.
/// </summary>
public sealed class AtHomeMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Read(string relative) => File.ReadAllText(Path.Combine(Client, relative.Replace('/', Path.DirectorySeparatorChar)));

    [Fact]
    public void WeekPage_HasTheAtHomeCardAboveTheDays()
    {
        var page = Read("Pages/WeekPage.razor");

        var card = page.IndexOf("week-at-home-title", StringComparison.Ordinal);
        var days = page.IndexOf("class=\"day-cards\"", StringComparison.Ordinal);
        Assert.True(card > 0 && days > 0 && card < days, "The At home card stands above the day cards.");
        Assert.Contains("GoButton Href=\"week/at-home\"", page, StringComparison.Ordinal);
    }

    [Fact]
    public void ShoppingPage_HasTheButtonTheGateAndTheCoveredSection()
    {
        var page = Read("Pages/ShoppingPage.razor");

        Assert.Contains("GoButton Href=\"week/at-home\"", page, StringComparison.Ordinal);
        // No lines before the At home list is read or failed.
        Assert.Contains("_rulesSettled && _atHomeSettled", page, StringComparison.Ordinal);
        Assert.Contains("_result.Covered.Count > 0", page, StringComparison.Ordinal);
        Assert.Contains("shopping-covered-title", page, StringComparison.Ordinal);
        // The sum takes the list off.
        Assert.Contains("RecipeText.Language, _atHome?.Items)", page, StringComparison.Ordinal);
    }

    [Fact]
    public void AtHomePage_HasItsRouteTheReadyHeadingAndTheAddSheet()
    {
        var page = Read("Pages/AtHomePage.razor");

        Assert.Contains("@page \"/week/at-home\"", page, StringComparison.Ordinal);
        Assert.Contains("ReadyHeading", page, StringComparison.Ordinal);
        Assert.Contains("<AtHomeSheet", page, StringComparison.Ordinal);
        Assert.Contains("<OfflineGate OnBack=\"OnBackAsync\">", page, StringComparison.Ordinal);
    }

    [Fact]
    public void AtHomeSheet_OffersTheReadyOptionBelowTheFindings()
    {
        var sheet = Read("Components/AtHomeSheet.razor");

        var options = sheet.IndexOf("at-home-options", StringComparison.Ordinal);
        var ready = sheet.IndexOf("ReadyOption", StringComparison.Ordinal);
        Assert.True(options > 0 && ready > options, "The ready-to-eat option comes after the ingredient options.");
        Assert.Contains("IngredientMatch.Find", sheet, StringComparison.Ordinal);
    }
}

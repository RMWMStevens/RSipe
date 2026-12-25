using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// Checks on the Statistics page's markup and the ways to it (docs/features/statistics.md). The client has no component
/// tests, so the markup is read as text. How it behaves in a browser is checked on a running app.
/// </summary>
public sealed class StatisticsMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Text(params string[] path) => File.ReadAllText(Path.Combine([Client, .. path]));

    [Fact]
    public void OnlyTheOffersPageLinksToIt()
    {
        var linking = Directory.EnumerateFiles(Client, "*.razor", SearchOption.AllDirectories)
            .Where(file => File.ReadAllText(file).Contains("href=\"statistics\"", StringComparison.Ordinal))
            .Select(Path.GetFileName);

        Assert.Equal(["OffersPage.razor"], linking);
    }

    [Theory]
    [InlineData("RecipePage.State.cs")]
    [InlineData("CookingPage.razor")]
    [InlineData("ContributedVariationPage.razor")]
    public void APageOfARecipe_KeepsTheWayBackToStatistics(string page) =>
        Assert.Contains("RecipeText.KnownFrom(FromAddress)", Text("Pages", page), StringComparison.Ordinal);

    [Fact]
    public void Page_HidesTheBarsFromScreenReaders_AndShowsTheAmountsOnlyWhenTheServerGivesThem()
    {
        Assert.Contains("<svg aria-hidden=\"true\">", Text("Components", "StatColumns.razor"), StringComparison.Ordinal);

        var page = Text("Pages", "StatisticsPage.razor");
        var condition = page.IndexOf("if (numbers.SavedCentsPerMonth is { } saved)", StringComparison.Ordinal);
        var credit = page.IndexOf("@OffersTexts[\"CreditLink\"]", StringComparison.Ordinal);
        var meals = page.IndexOf("@Text[\"Meals\"]", StringComparison.Ordinal);
        Assert.True(condition > 0 && credit > condition && meals > credit);
    }

    [Fact]
    public void Page_ShowsTheSignInNoticeInsteadOfTheNumbers_WhenTheSessionEnds()
    {
        var page = Text("Pages", "StatisticsPage.razor");
        var condition = page.IndexOf("@if (!Account.IsSignedIn)", StringComparison.Ordinal);
        var notice = page.IndexOf("<SignedOutNotice />", StringComparison.Ordinal);
        var numbers = page.IndexOf("else if (_outcome != ApiOutcome.Ok", StringComparison.Ordinal);
        Assert.True(condition > 0 && notice > condition && numbers > notice);
        // A kept SignedOut outcome would sign a member out again right after they sign in on this page.
        Assert.Matches(@"await Account\.SessionEndedAsync\(\);\s+return;", page);
    }

    // The safety and privacy facts stay in sight in the short texts themselves (R8): "Kept for 12 months" on the
    // cooked line and the remember help, "An aid, not a guarantee" on the food rules page. The uses and what the
    // groups see are behind the (i), read by the test below.
    [Theory]
    [InlineData("CookedStrings.resx", "FoodStrings.resx", "12 months", "not a guarantee")]
    [InlineData("CookedStrings.nl.resx", "FoodStrings.nl.resx", "12 maanden", "geen garantie")]
    public void TheShortTexts_KeepTheSafetyFactsInSight(string cookedFile, string foodFile, string kept, string aid)
    {
        var cooked = ResourceTexts.Read(cookedFile);
        foreach (var key in (string[])["KeptLine", "RememberHelp"])
        {
            Assert.Contains(kept, cooked[key], StringComparison.Ordinal);
        }

        Assert.Contains(aid, ResourceTexts.Read(foodFile)["FoodRulesAid"], StringComparison.Ordinal);
    }

    // The uses and what the groups see stay behind the (i), so this test reads the More keys (docs/features/info-button.md).
    [Theory]
    [InlineData("CookedStrings.resx", "Statistics", "without names")]
    [InlineData("CookedStrings.nl.resx", "Statistieken", "zonder namen")]
    public void TheCookedTexts_SayWhatTheGroupSees(string file, string page, string names)
    {
        var texts = ResourceTexts.Read(file);
        foreach (var key in (string[])["KeptLineMore", "RememberHelpMore"])
        {
            Assert.Contains(page, texts[key], StringComparison.Ordinal);
            Assert.Contains(names, texts[key], StringComparison.Ordinal);
        }
    }
}

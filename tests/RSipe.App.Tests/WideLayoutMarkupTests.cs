using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The wide layout's marks in the pages' markup (docs/features/wide-layout.md): the seven pages mark their title
/// row `wide-page` while a member is signed in, so the width is there from the first render and a signed-out
/// visitor keeps the 40rem column, and one group's page puts its parts in this order on every size: name,
/// people, Add people, the others' rules, the extra rules, Leave, Delete. The client has no component tests, so
/// the markup is read as text.
/// </summary>
public sealed class WideLayoutMarkupTests
{
    private static readonly string Client = Path.Combine(Repository.Root(), "src", "RSipe.Client");

    private static string Page(string name) => File.ReadAllText(Path.Combine(Client, "Pages", name));

    [Fact]
    public void SevenPages_MarkTheTitleRowWideWhileSignedIn()
    {
        foreach (var page in new[] { "AccountPage.razor", "GroupsPage.razor", "GroupPage.razor", "FoodRulesPage.razor", "SettingsPage.razor", "WeekPage.razor", "ShoppingPage.razor" })
        {
            var markup = Page(page);
            var top = markup.IndexOf("<div class=\"page-top", StringComparison.Ordinal);
            Assert.True(top >= 0, $"{page}: has a title row.");
            var line = markup[top..markup.IndexOf('\n', top)];
            Assert.Contains("@(Account.IsSignedIn ? \" wide-page\" : null)", line, StringComparison.Ordinal);
        }
    }

    [Fact]
    public void GroupPage_PutsLeaveAndDeleteAfterTheExtraRules()
    {
        var page = Page("GroupPage.razor");

        var name = page.IndexOf("class=\"group-form\"", StringComparison.Ordinal);
        var people = page.IndexOf("aria-labelledby=\"group-people-title\"", StringComparison.Ordinal);
        var add = page.IndexOf("aria-labelledby=\"group-add-title\"", StringComparison.Ordinal);
        var others = page.IndexOf("aria-labelledby=\"group-people-rules-title\"", StringComparison.Ordinal);
        var extra = page.IndexOf("aria-labelledby=\"group-rules-title\"", StringComparison.Ordinal);
        var leave = page.IndexOf("@onclick=\"AskOrLeaveAsync\"", StringComparison.Ordinal);
        var delete = page.IndexOf("@onclick=\"AskDelete\"", StringComparison.Ordinal);
        Assert.True(name >= 0 && people > name && add > people && others > add && extra > others && leave > extra && delete > leave,
            "The order is: name, people, Add people, the others' rules, the extra rules, Leave, Delete.");
    }
}

using RSipe.Lib.Text;

namespace RSipe.Lib.Tests.Text;

public class MainNavigationTests
{
    [Theory]
    [InlineData("", MainTab.Recipes)]
    [InlineData("find", MainTab.Recipes)]
    [InlineData("offers", MainTab.Recipes)]
    [InlineData("statistics", MainTab.Recipes)]
    [InlineData("recipes/12", MainTab.Recipes)]
    [InlineData("recipes/-3?v=2#step-1", MainTab.Recipes)]
    [InlineData("not-found", MainTab.Recipes)]
    [InlineData("week", MainTab.Week)]
    [InlineData("week/at-home", MainTab.Week)]
    [InlineData("shopping", MainTab.Shopping)]
    [InlineData("recipes/import", MainTab.New)]
    [InlineData("recipes/import/4", MainTab.New)]
    [InlineData("scan", MainTab.New)]
    [InlineData("products/8712345678906", MainTab.New)]
    [InlineData("account", MainTab.You)]
    [InlineData("account/groups/2", MainTab.You)]
    [InlineData("settings", MainTab.You)]
    [InlineData("about", MainTab.You)]
    [InlineData("swaps", MainTab.You)]
    [InlineData("people", MainTab.You)]
    [InlineData("ingredients", MainTab.You)]
    [InlineData("start-times", MainTab.You)]
    public void TabOf_ReturnsTheTabOfThePage(string path, MainTab tab) =>
        Assert.Equal(tab, MainNavigation.TabOf(path));

    [Theory]
    [InlineData("recipes/new")]
    [InlineData("recipes/new?from=week")]
    [InlineData("recipes/12/edit")]
    [InlineData("recipes/-3/edit/steps")]
    [InlineData("recipes/12/variations/new")]
    [InlineData("recipes/12/variations/3/edit")]
    [InlineData("recipes/12/cook?v=2")]
    public void HidesBar_EditorFormOrCooking_IsTrue(string path) =>
        Assert.True(MainNavigation.HidesBar(path));

    [Theory]
    [InlineData("")]
    [InlineData("recipes/12")]
    [InlineData("recipes/import")]
    [InlineData("week")]
    [InlineData("account/delete")]
    public void HidesBar_OtherPage_IsFalse(string path) =>
        Assert.False(MainNavigation.HidesBar(path));

    [Theory]
    [InlineData("", "", "page")]
    [InlineData("recipes/12", "", "true")]
    [InlineData("week?x=1", "week", "page")]
    [InlineData("recipes/import", "recipes/new", "true")]
    [InlineData("week", "", null)]
    public void CurrentMark_PageAndTab_MarksTheTabOfThePage(string path, string address, string? mark) =>
        Assert.Equal(mark, MainNavigation.CurrentMark(path, address));

    [Theory]
    [InlineData("week?x=1", "week", false, "page")]
    [InlineData("account/groups/2", "account", false, null)]
    [InlineData("account/groups/2", "account", true, "true")]
    [InlineData("", "week", true, null)]
    public void ButtonMark_PageUnderTheButtons_MarksItOnlyAsATab(string path, string address, bool tab, string? mark) =>
        Assert.Equal(mark, MainNavigation.ButtonMark(path, address, tab));
}

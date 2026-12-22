using RSipe.Lib.Text;

namespace RSipe.Client.Layout;

/// <summary>The <c>aria-current</c> of a tab of the bottom bar, which css/navigation.css also marks for the eye.</summary>
internal static class TabMark
{
    /// <summary>
    /// "page" on the tab's own page, "true" on a page under it (a recipe under Recipes), and null on another tab's.
    /// <paramref name="address"/> is the tab's page, relative to the base address.
    /// </summary>
    public static string? Of(string path, MainTab tab, string address) =>
        path.Split('?', '#')[0] == address ? "page" : MainNavigation.TabOf(path) == tab ? "true" : null;
}

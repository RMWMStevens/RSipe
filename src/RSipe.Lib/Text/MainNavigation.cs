namespace RSipe.Lib.Text;

/// <summary>The five places of the bottom bar.</summary>
public enum MainTab
{
    Recipes,
    Week,
    New,
    Shopping,
    You,
}

/// <summary>
/// The bottom bar's rules per page, from the path relative to the app's base address (docs/features/main-navigation.md):
/// which tab a page belongs to, and on which pages the bar is away.
/// </summary>
public static class MainNavigation
{
    /// <summary>The tab of the page at <paramref name="path"/>. A query or fragment does not count.</summary>
    public static MainTab TabOf(string path)
    {
        var parts = Parts(path);
        return parts switch
        {
            ["week", ..] => MainTab.Week,
            ["shopping", ..] => MainTab.Shopping,
            ["offers" or "statistics", ..] => MainTab.Recipes,
            ["recipes", "new" or "import", ..] or ["scan" or "products", ..] => MainTab.New,
            ["account" or "settings" or "about" or "people" or "ingredients" or "swaps" or "start-times", ..] => MainTab.You,
            _ => MainTab.Recipes,
        };
    }

    /// <summary>
    /// True for a page with its own buttons at the bottom or a task of its own: the recipe editor, a variation form and
    /// cooking mode. A tap on a tab there would leave the typed text or the step.
    /// </summary>
    public static bool HidesBar(string path) => Parts(path) switch
    {
        ["recipes", "new"] => true,
        ["recipes", _, "edit" or "cook", ..] => true,
        ["recipes", _, "variations", ..] => true,
        _ => false,
    };

    /// <summary>
    /// A tab's <c>aria-current</c>, which css/navigation.css also marks for the eye: "page" on the tab's own page, "true"
    /// on a page under it (a recipe under Recipes), and null on another tab's. <paramref name="address"/> is the tab's
    /// page, relative to the base address.
    /// </summary>
    public static string? CurrentMark(string path, string address) =>
        Page(path) == address ? "page" : TabOf(path) == TabOf(address) ? "true" : null;

    /// <summary>
    /// The <c>aria-current</c> of a button that is a tab or sits in the header: the header's button is marked only on its
    /// own page, not on the pages under it.
    /// </summary>
    public static string? ButtonMark(string path, string address, bool tab) =>
        tab || Page(path) == address ? CurrentMark(path, address) : null;

    private static string Page(string path) => path.Split('?', '#')[0];

    private static string[] Parts(string path) =>
        Page(path).Split('/', StringSplitOptions.RemoveEmptyEntries);
}

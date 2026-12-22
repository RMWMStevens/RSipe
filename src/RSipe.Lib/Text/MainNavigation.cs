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
/// The bottom bar's rules per page, from the path relative to the app's base address (docs/features/navigation.md):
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

    private static string[] Parts(string path) =>
        path.Split('?', '#')[0].Split('/', StringSplitOptions.RemoveEmptyEntries);
}

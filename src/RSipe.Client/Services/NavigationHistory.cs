using Microsoft.AspNetCore.Components;

namespace RSipe.Client.Services;

/// <summary>
/// Moves to a page of the app without stacking history entries (docs/features/navigation.md). A plain link or
/// <c>NavigateTo</c> pushes an entry, so the back button to Recipes from a recipe leaves start, recipe and start, and the phone's Back
/// on the start screen goes to the recipe instead of leaving the app.
/// </summary>
internal static class NavigationHistory
{
    /// <summary>
    /// Goes to <paramref name="address"/>, relative to the base address. When the entry before this one is that address,
    /// it goes back to it. Else the start screen (an empty address) takes the place of this entry, and any other address
    /// is pushed as a link would. The entry before is not known for the first entry of a window or an entry the script
    /// did not make, so a page opened from a link or a restart goes to the fixed address.
    /// </summary>
    public static void BackOrTo(this NavigationManager navigation, string address) =>
        BackOr(navigation, address, replace: address.Length == 0);

    /// <summary>
    /// Goes to <paramref name="address"/>, relative to the base address. When the entry before this one is that address, it goes
    /// back to it. Else this entry takes the place of the address. For a page that leads on to a page of its own history (the
    /// import, to the new recipe it filled): the entry it came from must not stay behind it.
    /// </summary>
    public static void BackOrReplace(this NavigationManager navigation, string address) =>
        BackOr(navigation, address, replace: true);

    private static void BackOr(NavigationManager navigation, string address, bool replace)
    {
        if (BrowserHistory.Previous() == Absolute(navigation, address))
        {
            BrowserHistory.Back();
            return;
        }

        navigation.NavigateTo(address, replace: replace);
    }

    /// <summary>
    /// Leaves the editor after a save and shows <paramref name="address"/> (the recipe) in the history without the editor's
    /// pages (docs/features/history-after-a-save.md). The editor's own entries (page 1, 2 and 3) are counted by
    /// <c>js/app.js</c>. When the entry before the editor is the recipe (the editor came from its Edit button), it goes back to
    /// that entry. When it is another page (the start screen, for a new recipe), it goes back to it and pushes the recipe. When
    /// that entry is not known, it goes back to the editor's first page and the recipe takes the place of that entry.
    /// </summary>
    public static async Task LeaveEditorAsync(this NavigationManager navigation, string address)
    {
        var depth = BrowserHistory.EditorDepth();
        var before = BrowserHistory.EditorBefore();
        if (depth == 0)
        {
            navigation.NavigateTo(address, replace: true);
            return;
        }

        if (before is null)
        {
            if (depth > 1)
            {
                await BrowserHistory.GoAndWaitAsync(1 - depth);
            }

            navigation.NavigateTo(address, replace: true);
            return;
        }

        if (WithoutQuery(before) == WithoutQuery(Absolute(navigation, address)))
        {
            BrowserHistory.Go(-depth);
            return;
        }

        // When the move did not come (the script warned), the recipe replaces this entry, as when the entry before is not known.
        var moved = await BrowserHistory.GoAndWaitAsync(-depth);
        navigation.NavigateTo(address, replace: !moved);
    }

    /// <summary>
    /// Shows <paramref name="address"/> in place of this entry and of the recipe page before it: the saved contributed variation
    /// replaces the form, and the recipe (shown with it picked) is in the history once. When the entry before is not that recipe,
    /// it replaces this entry only. <paramref name="recipeAddress"/> is the recipe page the form belongs to.
    /// </summary>
    public static async Task ReplaceRecipeAsync(this NavigationManager navigation, string recipeAddress, string address)
    {
        if (WithoutQuery(BrowserHistory.Previous()) == WithoutQuery(Absolute(navigation, recipeAddress)))
        {
            await BrowserHistory.GoAndWaitAsync(-1);
        }

        navigation.NavigateTo(address, replace: true);
    }

    private static string Absolute(NavigationManager navigation, string address) => navigation.ToAbsoluteUri(address).AbsoluteUri.Split('#')[0];

    private static string? WithoutQuery(string? address) => address?.Split('#')[0].Split('?')[0];
}

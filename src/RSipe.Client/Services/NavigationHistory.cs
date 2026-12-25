using Microsoft.AspNetCore.Components;

namespace RSipe.Client.Services;

/// <summary>
/// Moves to a page of the app without stacking history entries (docs/features/back-and-quitting.md). The start screen is
/// the bottom of the history, once. A plain link or <c>NavigateTo</c> pushes an entry, for a page further into the same
/// place. A way back adds none, and the main places (the tabs and the top bar's buttons) sit right on the start screen.
/// </summary>
public static class NavigationHistory
{
    /// <summary>
    /// The way back to <paramref name="address"/>, relative to the base address; an empty one is the start screen, reached
    /// by going back over every entry above it. For any other address: when the entry before this one is that address, it
    /// goes back to it, else the address takes the place of this entry.
    /// </summary>
    public static void BackOrTo(this NavigationManager navigation, string address) =>
        navigation.BackOrTo(address, BrowserHistory.Previous, BrowserHistory.Back, BrowserHistory.ToHome);

    /// <summary>
    /// The rule of <see cref="BackOrTo(NavigationManager, string)"/>, with the browser's history passed in.
    /// <paramref name="toHome"/> returns false when no entry is above the start screen.
    /// </summary>
    public static void BackOrTo(this NavigationManager navigation, string address, Func<string?> previous, Action back, Func<bool> toHome)
    {
        if (address.Length == 0)
        {
            if (!toHome())
            {
                navigation.NavigateTo("", replace: true);
            }

            return;
        }

        if (previous() == Absolute(navigation, address))
        {
            back();
            return;
        }

        navigation.NavigateTo(address, replace: true);
    }

    /// <summary>
    /// Opens one of the main places (week, new recipe, shopping list, account) right on the start screen, whatever was
    /// open: the entries above the start screen go first, without a page drawn for that move.
    /// </summary>
    public static Task GoToPlaceAsync(this NavigationManager navigation, string address) =>
        navigation.GoToPlaceAsync(address, BrowserHistory.LeaveForPlaceAsync);

    /// <summary>
    /// The rule of <see cref="GoToPlaceAsync(NavigationManager, string)"/>, with the browser's history passed in.
    /// <paramref name="leave"/> returns false while another move is on its way (a second tap): then nothing happens.
    /// </summary>
    public static async Task GoToPlaceAsync(this NavigationManager navigation, string address, Func<Task<bool>> leave)
    {
        if (await leave())
        {
            navigation.NavigateTo(address);
        }
    }

    /// <summary>
    /// <see cref="BackOrTo(NavigationManager, string)"/> for a page that may be open with a query (the recipe with a picked
    /// variation, a week plan of one group): when the entry before is that page with any query, it goes back to it as it
    /// was. Else the address takes the place of this entry.
    /// </summary>
    public static void BackOrToAnyQuery(this NavigationManager navigation, string address) =>
        navigation.BackOrToAnyQuery(address, BrowserHistory.Previous(), BrowserHistory.Back);

    /// <summary>The rule of <see cref="BackOrToAnyQuery(NavigationManager, string)"/>, with the browser's history passed in.</summary>
    public static void BackOrToAnyQuery(this NavigationManager navigation, string address, string? previous, Action back)
    {
        if (WithoutQuery(previous) == WithoutQuery(Absolute(navigation, address)))
        {
            back();
            return;
        }

        navigation.NavigateTo(address, replace: true);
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

    /// <summary>
    /// Leaves a version of the history after its restore and shows the recipe: the history page goes too, so Back on the
    /// recipe does not show it. It goes back to the recipe page, also one opened with a query (a picked variation). Without
    /// that page before them, the recipe takes the place of this entry.
    /// </summary>
    public static Task LeaveVersionAsync(this NavigationManager navigation, int recipeId) =>
        navigation.LeaveVersionAsync(recipeId, BrowserHistory.Previous, BrowserHistory.Back, BrowserHistory.GoAndWaitAsync);

    /// <summary>The rule of <see cref="LeaveVersionAsync(NavigationManager, int)"/>, with the browser's history passed in.</summary>
    public static async Task LeaveVersionAsync(
        this NavigationManager navigation, int recipeId, Func<string?> previous, Action back, Func<int, Task<bool>> goAndWait)
    {
        var recipe = $"recipes/{recipeId}";
        if (WithoutQuery(previous()) == Absolute(navigation, $"{recipe}/history"))
        {
            await goAndWait(-1);
        }

        if (WithoutQuery(previous()) == Absolute(navigation, recipe))
        {
            back();
            return;
        }

        navigation.NavigateTo(recipe, replace: true);
    }

    private static string Absolute(NavigationManager navigation, string address) => navigation.ToAbsoluteUri(address).AbsoluteUri.Split('#')[0];

    private static string? WithoutQuery(string? address) => address?.Split('#')[0].Split('?')[0];
}

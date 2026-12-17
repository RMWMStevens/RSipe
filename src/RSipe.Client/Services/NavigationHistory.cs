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
    public static void BackOrTo(this NavigationManager navigation, string address)
    {
        var target = navigation.ToAbsoluteUri(address).AbsoluteUri.Split('#')[0];
        if (BrowserHistory.Previous() == target)
        {
            BrowserHistory.Back();
            return;
        }

        navigation.NavigateTo(address, replace: address.Length == 0);
    }
}

using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The switch "Show recipe history" of the Settings page, kept on this device in <c>localStorage</c> and off until the member
/// turns it on. It only shows the way to the history: the server keeps versions either way. A sign-out does not clear it.
/// One per app.
/// </summary>
public sealed class HistoryChoice(BrowserStorage storage)
{
    /// <summary>The key of the switch in <c>localStorage</c>.</summary>
    private const string StorageKey = "rsipe.history";

    private const string On = "on";

    private bool? _shown;

    public bool Shown
    {
        get => _shown ??= storage.Get(StorageKey) == On;
        set
        {
            _shown = value;
            storage.Set(StorageKey, value ? On : "off");
        }
    }

    /// <summary>
    /// Returns whether the recipe page offers History: with the switch on, for a recipe on the server that is the member's
    /// own, or any published one for the <paramref name="admin"/>. While a save waits on this device
    /// (<paramref name="kept"/>), the server's history is behind.
    /// </summary>
    public bool Offers(RecipeDetails recipe, DeviceRecipe? kept, bool admin) =>
        Shown && recipe.Id > 0 && (recipe.IsMine || (admin && !recipe.IsDraft)) && kept is not { IsUnsent: true } && kept?.Problem != DeviceProblem.Gone;
}

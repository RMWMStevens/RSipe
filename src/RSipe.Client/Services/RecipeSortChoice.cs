using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The order the member picked for the start screen, kept on this device in <c>localStorage</c> as plain text, so it
/// is known before the first render. It is not a member's data: a sign-out does not clear it, as with the theme.
/// One per app. The Find page has its own (<see cref="FindSortChoice"/>).
/// </summary>
public class RecipeSortChoice(BrowserStorage storage)
{
    private RecipeSortBy? _value;

    /// <summary>The key of the pick in <c>localStorage</c>.</summary>
    protected virtual string StorageKey => "rsipe.sort";

    /// <summary>The order used until the member picks one.</summary>
    protected virtual RecipeSortBy Fallback => RecipeSortBy.Newest;

    public RecipeSortBy Value
    {
        get => _value ??= RecipeSorter.Parse(storage.Get(StorageKey), Fallback);
        set
        {
            _value = value;
            storage.Set(StorageKey, RecipeSorter.Key(value));
        }
    }
}

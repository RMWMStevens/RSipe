using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The order the member picked for the start screen, kept on this device in <c>localStorage</c> as plain text, so it
/// is known before the first render. It is not a member's data: a sign-out does not clear it, as with the theme.
/// One per app.
/// </summary>
public sealed class RecipeSortChoice(BrowserStorage storage)
{
    private const string StorageKey = "rsipe.sort";

    private RecipeSortBy? _value;

    public RecipeSortBy Value
    {
        get => _value ??= RecipeSorter.Parse(storage.Get(StorageKey));
        set
        {
            _value = value;
            storage.Set(StorageKey, RecipeSorter.Key(value));
        }
    }
}

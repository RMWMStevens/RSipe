using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// Whose recipes the member picked for the start screen (All, Mine, Others), kept on this device in <c>localStorage</c> as
/// plain text, so it is known before the first render. It is not a member's data: a sign-out does not clear it, as with
/// the sort. One per app.
/// </summary>
public sealed class RecipeOwnerChoice(BrowserStorage storage)
{
    /// <summary>The key of the pick in <c>localStorage</c>.</summary>
    private const string StorageKey = "rsipe.owner";

    private RecipeOwner? _value;

    public RecipeOwner Value
    {
        get => _value ??= RecipeOwnerFilter.Parse(storage.Get(StorageKey));
        set
        {
            _value = value;
            storage.Set(StorageKey, RecipeOwnerFilter.Key(value));
        }
    }
}

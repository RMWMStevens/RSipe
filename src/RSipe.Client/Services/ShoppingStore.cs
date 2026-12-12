using RSipe.Lib.Shopping;

namespace RSipe.Client.Services;

/// <summary>
/// The shopping list on the device: the recipes the cook picked, at their servings, and the staples the
/// cook moved onto the list. A reload, a restart or a tab that the phone closed keeps it, until
/// "Clear list" or a sign-out. One per app.
/// </summary>
/// <remarks>
/// The list is plain text in <c>localStorage</c> (<c>rsipe.shopping</c>, <see cref="ShoppingText"/>), read the
/// first time something asks for it, which is after the first render (docs/fast-start.md, rules 3 and 5).
/// The rules (at most 20 recipes, what leaves with the last recipe) are in <see cref="ShoppingList"/>.
/// <see cref="AccountStore.SignedOutAsync"/> calls <see cref="Clear"/>, as it does for the other data of a
/// member, so the next person on the device sees no recipe names or choices of the last one.
/// </remarks>
public sealed class ShoppingStore(BrowserStorage storage)
{
    private const string StorageKey = "rsipe.shopping";

    private ShoppingList? _list;

    /// <summary>Raised when the list changes, so the header's count follows.</summary>
    public event Action? Changed;

    public IReadOnlyList<ShoppingPick> Picks => Load().Picks;

    /// <summary>The catalogue ids of the staples the cook moved onto the list.</summary>
    public IReadOnlySet<int> MovedStaples => Load().MovedStaples;

    /// <summary>The number of recipes on the list.</summary>
    public int Count => Load().Picks.Count;

    /// <summary>Puts a recipe on the list at <paramref name="servings"/>, or changes its servings.</summary>
    public ShoppingSet Set(int recipeId, decimal servings)
    {
        var result = Load().Set(recipeId, servings);
        if (result is ShoppingSet.Added or ShoppingSet.Changed)
        {
            Persist();
        }

        return result;
    }

    /// <summary>Takes a recipe off the list.</summary>
    public void Remove(int recipeId)
    {
        Load().Remove(recipeId);
        Persist();
    }

    /// <summary>Moves a staple onto the list.</summary>
    public void MoveStaple(int ingredientId)
    {
        Load().MoveStaple(ingredientId);
        Persist();
    }

    /// <summary>Empties the list: for "Clear list", and for the end of a session.</summary>
    public void Clear()
    {
        Load().Clear();
        Persist();
    }

    private void Persist()
    {
        storage.Set(StorageKey, ShoppingText.Encode(Load()));
        Changed?.Invoke();
    }

    private ShoppingList Load() => _list ??= ShoppingText.Decode(storage.Get(StorageKey));
}

using RSipe.Lib.Shopping;

namespace RSipe.Client.Services;

/// <summary>
/// The shopping list on the device: the recipes the cook picked, at their servings, with the variation shown and whether the swaps
/// were on (never the lines themselves), and the staples the cook moved onto the list. A reload, a restart or a tab that the phone closed keeps it, until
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

    /// <summary>Raised after <see cref="Restore"/> put a recipe back, so an open shopping page shows it.</summary>
    public event Action? Restored;

    public IReadOnlyList<ShoppingPick> Picks => Load().Picks;

    /// <summary>The catalogue ids of the staples the cook moved onto the list.</summary>
    public IReadOnlySet<int> MovedStaples => Load().MovedStaples;

    /// <summary>The number of recipes on the list.</summary>
    public int Count => Load().Picks.Count;

    /// <summary>
    /// Puts a recipe on the list at <paramref name="servings"/>, or changes its servings: a recipe on the list keeps its variation
    /// and swaps state, a new one reads "as the recipe opens" (<see cref="ShoppingList.Set(int, decimal)"/>).
    /// </summary>
    public ShoppingSet Set(int recipeId, decimal servings) => Saved(Load().Set(recipeId, servings));

    /// <summary>The week plan's Add: as <see cref="Set(int, decimal)"/>, with the day the recipe is shopped for.</summary>
    public ShoppingSet Set(int recipeId, decimal servings, DateOnly? shoppingDay) => Saved(Load().Set(recipeId, servings, shoppingDay));

    /// <summary>Puts a recipe on the list as <paramref name="pick"/> says, replacing the pick it had (<see cref="ShoppingList.Set(ShoppingPick)"/>).</summary>
    public ShoppingSet Set(ShoppingPick pick) => Saved(Load().Set(pick));

    /// <summary>Takes a recipe off the list, and returns what went (<see cref="ShoppingList.Remove"/>).</summary>
    public ShoppingRemoved? Remove(int recipeId)
    {
        var removed = Load().Remove(recipeId);
        Persist();
        return removed;
    }

    /// <summary>Puts a removed recipe back (<see cref="ShoppingList.Restore"/>): the message's Undo.</summary>
    public void Restore(ShoppingRemoved removed)
    {
        if (Saved(Load().Restore(removed)) == ShoppingSet.Added)
        {
            Restored?.Invoke();
        }
    }

    /// <summary>A recipe made on this device got its id on the server: its pick goes on under that id.</summary>
    public void Rename(int recipeId, int newId)
    {
        if (Load().Rename(recipeId, newId))
        {
            Persist();
        }
    }

    /// <summary>
    /// Gives each pick the id its recipe has on the server, by <paramref name="sentAs"/>: another tab may have sent a new
    /// recipe that is on this list under its negative id.
    /// </summary>
    public void FollowSent(Func<int, int?> sentAs)
    {
        foreach (var pick in Picks.ToArray())
        {
            if (sentAs(pick.RecipeId) is { } sent)
            {
                Rename(pick.RecipeId, sent);
            }
        }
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

    private ShoppingSet Saved(ShoppingSet result)
    {
        if (result is ShoppingSet.Added or ShoppingSet.Changed)
        {
            Persist();
        }

        return result;
    }

    private void Persist()
    {
        storage.Set(StorageKey, ShoppingText.Encode(Load()));
        Changed?.Invoke();
    }

    private ShoppingList Load() => _list ??= ShoppingText.Decode(storage.Get(StorageKey));
}

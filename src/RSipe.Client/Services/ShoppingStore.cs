using System.Text.Json;
using RSipe.Lib;
using RSipe.Lib.Food;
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
/// The guests of a recipe (<see cref="ShoppingGuests"/>) are JSON in a key of their own (<c>rsipe.shopping-guests</c>), so
/// an app that does not know them leaves them alone. A rule can be health data: they are never logged.
/// <see cref="AccountStore.SignedOutAsync"/> calls <see cref="Clear"/>, as it does for the other data of a
/// member, so the next person on the device sees no recipe names or choices of the last one.
/// </remarks>
public sealed class ShoppingStore(BrowserStorage storage)
{
    private const string StorageKey = "rsipe.shopping";
    private const string GuestsKey = "rsipe.shopping-guests";

    private ShoppingList? _list;
    private Dictionary<int, ShoppingGuests>? _guests;

    // The guests of the recipes removed since the app started, for the message's Undo.
    private readonly Dictionary<int, ShoppingGuests> _removedGuests = [];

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

    /// <summary>The guests of a recipe on the list, or <see langword="null"/> for none.</summary>
    public ShoppingGuests? GuestsOf(int recipeId) => LoadGuests().GetValueOrDefault(recipeId);

    /// <summary>
    /// The recipe page's Add: the list takes that page's guests, instead of the ones it had. With a
    /// <paramref name="meal"/> the list keeps the meal, also with a rule of it stopped on the page, else the
    /// <paramref name="rules"/>; with neither, nothing.
    /// </summary>
    public void SetGuests(int recipeId, GuestRules? rules, int? meal) =>
        KeepGuests(recipeId, meal is { } id ? new ShoppingGuests(null, [id]) : rules is null ? null : new ShoppingGuests(rules, []));

    /// <summary>The week plan's Add: the meals with guests of the recipe are <paramref name="meals"/>. The recipe page's rules stay.</summary>
    public void SetGuestMeals(int recipeId, int[] meals)
    {
        var rules = GuestsOf(recipeId)?.Rules;
        KeepGuests(recipeId, rules is null && meals.Length == 0 ? null : new ShoppingGuests(rules, meals));
    }

    /// <summary>A removed week plan meal was put back under a new id: the list reads its guest rules there.</summary>
    public void RenameMeal(int meal, int newMeal)
    {
        foreach (var (recipeId, guests) in LoadGuests().Where(kept => kept.Value.Meals.Contains(meal)).ToArray())
        {
            KeepGuests(recipeId, guests with { Meals = [.. guests.Meals.Select(id => id == meal ? newMeal : id).Distinct()] });
        }
    }

    /// <summary>Takes a recipe off the list, and returns what went (<see cref="ShoppingList.Remove"/>).</summary>
    public ShoppingRemoved? Remove(int recipeId)
    {
        var removed = Load().Remove(recipeId);
        Persist();
        if (removed is not null && GuestsOf(recipeId) is { } guests)
        {
            _removedGuests[recipeId] = guests;
            KeepGuests(recipeId, null);
        }

        return removed;
    }

    /// <summary>Puts a removed recipe back (<see cref="ShoppingList.Restore"/>): the message's Undo.</summary>
    public void Restore(ShoppingRemoved removed)
    {
        if (Saved(Load().Restore(removed)) == ShoppingSet.Added)
        {
            if (_removedGuests.Remove(removed.Pick.RecipeId, out var guests))
            {
                KeepGuests(removed.Pick.RecipeId, guests);
            }

            Restored?.Invoke();
        }
    }

    /// <summary>A recipe made on this device got its id on the server: its pick goes on under that id.</summary>
    public void Rename(int recipeId, int newId)
    {
        if (Load().Rename(recipeId, newId))
        {
            if (GuestsOf(recipeId) is { } guests)
            {
                KeepGuests(recipeId, null);
                KeepGuests(newId, guests);
            }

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
        _removedGuests.Clear();
        LoadGuests().Clear();
        storage.Set(GuestsKey, "");
        Persist();
    }

    private void KeepGuests(int recipeId, ShoppingGuests? guests)
    {
        var all = LoadGuests();
        if (guests is not null)
        {
            all[recipeId] = guests;
        }
        else if (!all.Remove(recipeId))
        {
            return;
        }

        storage.Set(GuestsKey, all.Count == 0 ? "" : JsonSerializer.Serialize(all, RSipeJsonContext.Default.DictionaryInt32ShoppingGuests));
    }

    private Dictionary<int, ShoppingGuests> LoadGuests()
    {
        if (_guests is null)
        {
            var stored = storage.Get(GuestsKey);
            try
            {
                _guests = string.IsNullOrEmpty(stored) ? null : JsonSerializer.Deserialize(stored, RSipeJsonContext.Default.DictionaryInt32ShoppingGuests);
            }
            catch (JsonException)
            {
                // Text this app cannot read: the list goes on without guests.
            }

            _guests ??= [];
        }

        return _guests;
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

using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;
using RSipe.Lib.Shopping;

namespace RSipe.App.Tests;

/// <summary>The shopping list on the device.</summary>
public sealed class ShoppingStoreTests
{
    private readonly FakeStorage _storage = new();

    [Fact]
    public void Set_KeepsTheListAcrossARestart()
    {
        var first = new ShoppingStore(_storage);
        first.Set(3, 4);
        first.Set(5, 2);
        first.Set(3, 6);
        first.MoveStaple(9);

        var restarted = new ShoppingStore(_storage);

        Assert.Equal([new ShoppingPick(3, 6), new ShoppingPick(5, 2)], restarted.Picks);
        Assert.Equal([9], restarted.MovedStaples);
        Assert.Equal(2, restarted.Count);
    }

    [Fact]
    public void Restore_PutsARemovedRecipeBack_KeepsItAndRaisesBothEvents()
    {
        var store = new ShoppingStore(_storage);
        store.Set(3, 4);
        store.MoveStaple(9);
        var removed = store.Remove(3);
        var events = new List<string>();
        store.Changed += () => events.Add("changed");
        store.Restored += () => events.Add("restored");

        store.Restore(removed!);

        Assert.Equal(["changed", "restored"], events);
        var restarted = new ShoppingStore(_storage);
        Assert.Equal([new ShoppingPick(3, 4)], restarted.Picks);
        Assert.Equal([9], restarted.MovedStaples);
    }

    [Fact]
    public void Set_APick_KeepsItsVariationAndSwapsStateAcrossARestart()
    {
        var first = new ShoppingStore(_storage);
        first.Set(new ShoppingPick(3, 4, 2, "Vegan"));
        first.Set(new ShoppingPick(5, 2, RecipeVariations.Original, null, true));
        first.Set(new ShoppingPick(7, 6));
        first.Set(3, 8);

        var restarted = new ShoppingStore(_storage);

        Assert.Equal([new ShoppingPick(3, 8, 2, "Vegan"), new ShoppingPick(5, 2, RecipeVariations.Original, null, true), new ShoppingPick(7, 6)], restarted.Picks);
    }

    [Fact]
    public void Set_APickThatChangesOnlyTheVariationOrTheSwaps_RaisesChanged_TheSameOneDoesNot()
    {
        var store = new ShoppingStore(_storage);
        var changed = 0;
        store.Changed += () => changed++;

        Assert.Equal(ShoppingSet.Added, store.Set(new ShoppingPick(3, 4, 1, "Vegan")));
        Assert.Equal(ShoppingSet.Same, store.Set(new ShoppingPick(3, 4, 1, "Vegan")));
        Assert.Equal(ShoppingSet.Changed, store.Set(new ShoppingPick(3, 4, 1, "Vegan", true)));
        Assert.Equal(ShoppingSet.Changed, store.Set(new ShoppingPick(3, 4)));

        Assert.Equal(3, changed);
    }

    [Fact]
    public void Count_FirstRead_ReadsStorageOnceAndNotAtConstruction()
    {
        var reads = 0;
        var storage = new FakeStorage { OnGet = _ => reads++ };

        var store = new ShoppingStore(storage);
        Assert.Equal(0, reads);

        _ = store.Count;
        _ = store.Count;
        Assert.Equal(1, reads);
    }

    [Fact]
    public void Set_SameServingsAgain_DoesNotRaiseChanged()
    {
        var store = new ShoppingStore(_storage);
        var changed = 0;
        store.Changed += () => changed++;

        Assert.Equal(ShoppingSet.Added, store.Set(3, 4));
        Assert.Equal(ShoppingSet.Same, store.Set(3, 4));
        Assert.Equal(ShoppingSet.Changed, store.Set(3, 5));

        Assert.Equal(2, changed);
    }

    [Fact]
    public void Set_WhenTheListIsFull_ChangesNothing()
    {
        var store = new ShoppingStore(_storage);
        for (var id = 1; id <= ShoppingList.Max; id++)
        {
            store.Set(id, 4);
        }
        var stored = _storage.Get("rsipe.shopping");
        var changed = 0;
        store.Changed += () => changed++;

        Assert.Equal(ShoppingSet.Full, store.Set(99, 4));

        Assert.Equal(stored, _storage.Get("rsipe.shopping"));
        Assert.Equal(0, changed);
    }

    [Fact]
    public void Clear_EmptiesTheListAndTheStoredCopy()
    {
        var store = new ShoppingStore(_storage);
        store.Set(3, 4);
        store.MoveStaple(9);

        store.Clear();

        Assert.Equal(0, store.Count);
        var restarted = new ShoppingStore(_storage);
        Assert.Empty(restarted.Picks);
        Assert.Empty(restarted.MovedStaples);
    }

    [Fact]
    public void Remove_TheLastRecipe_AlsoResetsTheMovedStaples()
    {
        var store = new ShoppingStore(_storage);
        store.Set(3, 4);
        store.MoveStaple(9);

        store.Remove(3);

        Assert.Empty(new ShoppingStore(_storage).MovedStaples);
    }

    [Fact]
    public void Count_DamagedStoredCopy_IsZero()
    {
        _storage.Set("rsipe.shopping", "v1\u001Egarbage\u001Enot a pick");

        Assert.Equal(0, new ShoppingStore(_storage).Count);
    }

    private const string GuestsKey = "rsipe.shopping-guests";

    private static readonly GuestRules Guests = new(DietLevel.Vegan, Allergens.Milk, [new IngredientName(6, "champignons", null, "mushrooms", null)]);

    [Fact]
    public void SetGuests_OfAMeal_KeepsTheMealAndNeverItsRules()
    {
        var store = new ShoppingStore(_storage);
        store.Set(3, 4);

        store.SetGuests(3, Guests, 7);

        var kept = new ShoppingStore(_storage).GuestsOf(3)!;
        Assert.Null(kept.Rules);
        Assert.Equal([7], kept.Meals);
        Assert.DoesNotContain("champignons", _storage.Get(GuestsKey)!, StringComparison.Ordinal);
    }

    [Fact]
    public void SetGuests_FromTheFilters_KeepsTheRules_ThroughSetGuestMeals()
    {
        var store = new ShoppingStore(_storage);
        store.Set(3, 4);
        store.SetGuests(3, Guests, null);

        store.SetGuestMeals(3, [7, 8]);

        var kept = new ShoppingStore(_storage).GuestsOf(3)!;
        Assert.Equal((DietLevel.Vegan, Allergens.Milk, 6), (kept.Rules!.Diet, kept.Rules.Allergens, Assert.Single(kept.Rules.Without).Id));
        Assert.Equal([7, 8], kept.Meals);
    }

    [Fact]
    public void RenameMeal_PointsEveryRecipeOfThatMealAtItsNewId()
    {
        var store = new ShoppingStore(_storage);
        store.Set(3, 4);
        store.Set(5, 2);
        store.SetGuestMeals(3, [7, 8]);
        store.SetGuestMeals(5, [7]);

        store.RenameMeal(7, 9);

        var kept = new ShoppingStore(_storage);
        Assert.Equal([9, 8], kept.GuestsOf(3)!.Meals);
        Assert.Equal([9], kept.GuestsOf(5)!.Meals);
    }

    [Fact]
    public void Guests_GoWithARemovedRecipe_AndComeBackWithUndo()
    {
        var store = new ShoppingStore(_storage);
        store.Set(3, 4);
        store.SetGuests(3, Guests, null);

        var removed = store.Remove(3);

        Assert.Null(store.GuestsOf(3));
        Assert.Null(new ShoppingStore(_storage).GuestsOf(3));
        store.Restore(removed!);
        Assert.NotNull(new ShoppingStore(_storage).GuestsOf(3)?.Rules);
    }

    [Fact]
    public void Guests_MoveWithARenamedRecipe_AndClearEmptiesTheStoredCopy()
    {
        var store = new ShoppingStore(_storage);
        store.Set(-1, 4);
        store.SetGuests(-1, Guests, null);

        store.Rename(-1, 12);

        var restarted = new ShoppingStore(_storage);
        Assert.Null(restarted.GuestsOf(-1));
        Assert.NotNull(restarted.GuestsOf(12));

        store.Clear();
        Assert.Null(store.GuestsOf(12));
        Assert.True(string.IsNullOrEmpty(_storage.Get(GuestsKey)));
    }

    [Fact]
    public void GuestsOf_UnreadableStoredText_IsNone()
    {
        _storage.Set(GuestsKey, "{not json");

        Assert.Null(new ShoppingStore(_storage).GuestsOf(3));
    }
}

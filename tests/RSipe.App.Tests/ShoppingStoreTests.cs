using RSipe.App.Tests.Support;
using RSipe.Client.Services;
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
}

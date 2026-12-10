using System.Xml.Linq;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Shopping;

namespace RSipe.App.Tests;

/// <summary>The shopping list on the device (R6) and the words its page needs in both languages (R8).</summary>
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
    public void Set_ReadsStorageOnlyWhenAskedNotAtConstruction()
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
    public void Set_RaisesChangedOnlyWhenTheListChanged()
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
            store.Set(id, 4);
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
    public void Remove_TheLastRecipeAlsoResetsTheMovedStaples()
    {
        var store = new ShoppingStore(_storage);
        store.Set(3, 4);
        store.MoveStaple(9);

        store.Remove(3);

        Assert.Empty(new ShoppingStore(_storage).MovedStaples);
    }

    [Fact]
    public void ADamagedStoredCopy_GivesAnEmptyList()
    {
        _storage.Set("rsipe.shopping", "v1\u001Egarbage\u001Enot a pick");

        Assert.Equal(0, new ShoppingStore(_storage).Count);
    }

    [Fact]
    public void EverySupermarketSection_HasAHeadingInBothLanguages()
    {
        var root = Repository.Root();
        var english = Keys(Path.Combine(root, "src", "RSipe.Client", "Resources", "Strings.resx"));
        var dutch = Keys(Path.Combine(root, "src", "RSipe.Client", "Resources", "Strings.nl.resx"));

        foreach (var section in Enum.GetValues<SupermarketSection>())
        {
            Assert.Contains($"ShopSection{section}", english);
            Assert.Contains($"ShopSection{section}", dutch);
        }
    }

    private static HashSet<string> Keys(string file) =>
        XDocument.Load(file).Root!.Elements("data").Select(data => (string)data.Attribute("name")!).ToHashSet(StringComparer.Ordinal);

    private sealed class FakeStorage : BrowserStorage
    {
        private readonly Dictionary<string, string> _items = [];

        public Action<string>? OnGet { get; init; }

        public override string? Get(string key)
        {
            OnGet?.Invoke(key);
            return _items.GetValueOrDefault(key);
        }

        public override void Set(string key, string value) => _items[key] = value;
    }
}

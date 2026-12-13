using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The order picked for the start screen, and the list copy a pin or an opening changes on the device.</summary>
public sealed class RecipeSortChoiceTests
{
    private static readonly DateTime Listed = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly FakeStorage _storage = new();

    [Fact]
    public void Value_NothingKept_IsNewest()
    {
        Assert.Equal(RecipeSortBy.Newest, new RecipeSortChoice(_storage).Value);
    }

    [Fact]
    public void Value_KeepsThePickAcrossARestart()
    {
        new RecipeSortChoice(_storage).Value = RecipeSortBy.TimeDescending;

        Assert.Equal(RecipeSortBy.TimeDescending, new RecipeSortChoice(_storage).Value);
    }

    [Fact]
    public void Value_ReadsStorageOnceAndNotAtConstruction()
    {
        var reads = 0;
        var storage = new FakeStorage { OnGet = _ => reads++ };

        var choice = new RecipeSortChoice(storage);
        Assert.Equal(0, reads);

        _ = choice.Value;
        _ = choice.Value;
        Assert.Equal(1, reads);
    }

    [Fact]
    public void ListStoreChange_ChangesOneRecipe_AndKeepsTheCopyOnTheDevice()
    {
        var store = new RecipeListStore(_storage);
        store.Update(
        [
            new RecipeSummary(1, "Soup", RecipeTypes.Dinner, 30, "Cook", false, false, ListedAt: Listed),
            new RecipeSummary(2, "Stew", RecipeTypes.Dinner, 60, "Cook", false, false, ListedAt: Listed),
        ]);

        store.Change(2, recipe => recipe with { PinnedAt = Listed.AddHours(1) });

        Assert.Null(store.Recipes![0].PinnedAt);
        Assert.Equal(Listed.AddHours(1), store.Recipes[1].PinnedAt);
        var restarted = new RecipeListStore(_storage);
        restarted.ReadCache();
        Assert.Equal(Listed.AddHours(1), restarted.Recipes![1].PinnedAt);
    }

    [Fact]
    public void ListStoreChange_NoListKnown_DoesNothing()
    {
        var store = new RecipeListStore(_storage);

        store.Change(2, recipe => recipe with { PinnedAt = Listed });

        Assert.Null(store.Recipes);
        Assert.Null(_storage.Get("rsipe.recipes"));
    }
}

using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>What a pin or an opening changes in the list copy on the device.</summary>
public sealed class RecipeListStoreTests
{
    private static readonly DateTime Listed = new(2026, 12, 1, 12, 0, 0, DateTimeKind.Utc);

    private readonly FakeStorage _storage = new();

    [Fact]
    public void Change_ChangesOneRecipe_AndKeepsTheCopyOnTheDevice()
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

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void SetPinned_ListDiffersFromTheServer_TakesTheServersPinAndKeepsItOnTheDevice(bool pinned)
    {
        var store = new RecipeListStore(_storage);
        store.Update([new RecipeSummary(1, "Soup", RecipeTypes.Dinner, 30, "Cook", false, true, ListedAt: Listed, PinnedAt: pinned ? null : Listed)]);

        store.SetPinned(1, pinned);

        Assert.Equal(pinned, store.Recipes![0].IsPinned);
        var restarted = new RecipeListStore(_storage);
        restarted.ReadCache();
        Assert.Equal(pinned, restarted.Recipes![0].IsPinned);
    }

    [Fact]
    public void SetPinned_ListAgrees_KeepsWhenItWasPinned()
    {
        var store = new RecipeListStore(_storage);
        store.Update([new RecipeSummary(1, "Soup", RecipeTypes.Dinner, 30, "Cook", false, true, ListedAt: Listed, PinnedAt: Listed)]);

        store.SetPinned(1, true);

        Assert.Equal(Listed, store.Recipes![0].PinnedAt);
    }

    [Fact]
    public void Remove_OneOfTwoRecipes_TakesItOut_AndKeepsTheCopyOnTheDevice()
    {
        var store = new RecipeListStore(_storage);
        store.Update(
        [
            new RecipeSummary(1, "Soup", RecipeTypes.Dinner, 30, "Cook", false, false, ListedAt: Listed),
            new RecipeSummary(2, "Stew", RecipeTypes.Dinner, 60, "Cook", false, false, ListedAt: Listed),
        ]);

        store.Remove(2);

        Assert.Equal([1], store.Recipes!.Select(recipe => recipe.Id));
        var restarted = new RecipeListStore(_storage);
        restarted.ReadCache();
        Assert.Equal([1], restarted.Recipes!.Select(recipe => recipe.Id));
    }

    [Fact]
    public void AddIfMissing_AddsAPinnedRecipeOfAnotherMember_OnceAndKeepsTheCopyOnTheDevice()
    {
        var store = new RecipeListStore(_storage);
        store.Update([new RecipeSummary(1, "Soup", RecipeTypes.Dinner, 30, "Cook", false, true, ListedAt: Listed)]);
        var pinned = new RecipeSummary(2, "Stew", RecipeTypes.Dinner, 60, "Other cook", false, false, ListedAt: Listed, PinnedAt: Listed.AddHours(1));

        store.AddIfMissing(pinned);
        store.AddIfMissing(pinned with { Name = "Changed" });

        Assert.Equal([1, 2], store.Recipes!.Select(recipe => recipe.Id));
        Assert.Equal("Stew", store.Recipes![1].Name);
        var restarted = new RecipeListStore(_storage);
        restarted.ReadCache();
        Assert.True(restarted.Recipes![1].IsPinned);
    }

    [Fact]
    public void AddIfMissing_NoListKnown_DoesNothing()
    {
        var store = new RecipeListStore(_storage);

        store.AddIfMissing(new RecipeSummary(2, "Stew", RecipeTypes.Dinner, 60, "Other cook", false, false, ListedAt: Listed));

        Assert.Null(store.Recipes);
        Assert.Null(_storage.Get("rsipe.recipes"));
    }

    [Fact]
    public void Remove_NoListKnown_DoesNothing()
    {
        var store = new RecipeListStore(_storage);

        store.Remove(2);

        Assert.Null(store.Recipes);
        Assert.Null(_storage.Get("rsipe.recipes"));
    }

    [Fact]
    public void Change_NoListKnown_DoesNothing()
    {
        var store = new RecipeListStore(_storage);

        store.Change(2, recipe => recipe with { PinnedAt = Listed });

        Assert.Null(store.Recipes);
        Assert.Null(_storage.Get("rsipe.recipes"));
    }
}

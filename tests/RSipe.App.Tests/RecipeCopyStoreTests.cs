using Microsoft.Extensions.Logging;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The kept copies of recipes: how the store reads and writes them, and how it behaves when the browser refuses.</summary>
public sealed class RecipeCopyStoreTests
{
    private readonly FakeRecipeCopies _backend = new();
    private readonly LogCapture _log = new();
    private readonly RecipeCopyStore _store;

    public RecipeCopyStoreTests()
    {
        _store = new RecipeCopyStore(_backend, LoggerFactory.Create(builder => builder.AddProvider(_log)).CreateLogger<RecipeCopyStore>());
    }

    internal static RecipeDetails Details(int id, int version = 1, string name = "Soup", RecipeTranslated? translated = null) =>
        new(id, name, null, RecipeTypes.Dinner, 4, YieldUnit.People, null, StepLayout.OneList,
            SourceKind.Own, null, null, null, false, true, "Cook", version, [], [], [], [], Translated: translated);

    [Fact]
    public async Task PutAsync_Recipe_ComesBackWholeAndIsListed()
    {
        var recipe = Details(5, version: 3, translated: new RecipeTranslated(null, Details(5, name: "Soep")));

        Assert.True(await _store.PutAsync(recipe, _store.Epoch));

        Assert.Equal(recipe.Name, (await _store.GetAsync(5))!.Name);
        Assert.Equal("Soep", (await _store.GetAsync(5))!.Translated!.English!.Name);
        var listed = await _store.ListAsync();
        Assert.Equal(new RecipeCopyInfo(3, true), listed[5]);
    }

    [Fact]
    public async Task ListAsync_CopyOfAnotherFormat_CountsAsOlderThanAnyVersion()
    {
        await _backend.PutAsync(5, 9, true, RecipeCopyStore.Format + 1, "{}");

        var listed = await _store.ListAsync();

        Assert.Equal(new RecipeCopyInfo(-1, false), listed[5]);
    }

    [Fact]
    public async Task GetAsync_NoCopy_IsNull()
    {
        Assert.Null(await _store.GetAsync(5));
        Assert.False(_store.IsBroken);
    }

    [Fact]
    public async Task GetAsync_DamagedCopy_IsNullAndGoesSoTheNextSyncFetchesItAgain()
    {
        await _backend.PutAsync(5, 1, false, RecipeCopyStore.Format, "{not json");

        Assert.Null(await _store.GetAsync(5));

        Assert.False(_store.IsBroken);
        Assert.Empty(_backend.Ids);
        Assert.Empty(_backend.Reports);
    }

    [Fact]
    public async Task RemoveAsync_Copy_GoesAndTheOthersStay()
    {
        await _store.PutAsync(Details(1), _store.Epoch);
        await _store.PutAsync(Details(2), _store.Epoch);

        await _store.RemoveAsync(1);

        Assert.Equal([2], _backend.Ids);
    }

    [Fact]
    public async Task ClearAsync_Copies_AllGoAndAnOlderJobWritesNothingMore()
    {
        var epoch = _store.Epoch;
        await _store.PutAsync(Details(1), epoch);

        await _store.ClearAsync();
        var kept = await _store.PutAsync(Details(2), epoch);

        Assert.False(kept);
        Assert.Empty(_backend.Ids);
    }

    [Fact]
    public async Task PutAsync_BrowserRefuses_ReportsOnceAndLaterCallsDoNothing()
    {
        _backend.Failing = true;

        Assert.False(await _store.PutAsync(Details(1), _store.Epoch));
        var callsAfterTheFirst = _backend.Calls;
        Assert.False(await _store.PutAsync(Details(2), _store.Epoch));
        Assert.Null(await _store.GetAsync(1));
        Assert.Empty(await _store.ListAsync());
        await _store.RemoveAsync(1);

        Assert.True(_store.IsBroken);
        Assert.Equal(callsAfterTheFirst, _backend.Calls);
        Assert.Single(_backend.Reports);
        Assert.DoesNotContain(_log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal));
    }

    [Fact]
    public async Task PutAsync_Refused_KeepsTheOlderCopyWhole()
    {
        await _store.PutAsync(Details(1, version: 1), _store.Epoch);
        _backend.Failing = true;
        await _store.PutAsync(Details(1, version: 2, name: "Changed"), _store.Epoch);
        _backend.Failing = false;

        Assert.Equal("Soup", (await new RecipeCopyStore(_backend, new LoggerFactory().CreateLogger<RecipeCopyStore>()).GetAsync(1))!.Name);
    }

    [Fact]
    public async Task ClearAsync_BrowserRefuses_ReportsOnceAndNoCopyIsReadAfterIt()
    {
        await _store.PutAsync(Details(3, name: "Ann's secret draft"), _store.Epoch);
        _backend.Failing = true;

        await _store.ClearAsync();
        _backend.Failing = false;

        Assert.True(_store.IsBroken);
        Assert.Single(_backend.Reports);
        Assert.Null(await _store.GetAsync(3));
    }
}

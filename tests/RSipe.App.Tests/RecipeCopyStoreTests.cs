using Microsoft.Extensions.Logging;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The kept copies of recipes: what the sync compares, and how the store behaves when the browser refuses.</summary>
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

    private static RecipeSummary Summary(int id, int version = 1, string? translatedName = null) =>
        new(id, "Soup", RecipeTypes.Dinner, null, "Cook", false, true, Version: version, TranslatedName: translatedName);

    [Fact]
    public void Of_NewChangedUnchangedAndLeft_FetchesTheFirstTwoAndDeletesTheLast()
    {
        var kept = new Dictionary<int, RecipeCopyInfo>
        {
            [2] = new(1, false),
            [3] = new(4, false),
            [9] = new(1, false),
        };

        var plan = RecipeCopyPlan.Of([Summary(1), Summary(2, version: 2), Summary(3, version: 4)], kept);

        Assert.Equal([1, 2], plan.Fetch);
        Assert.Equal([9], plan.Delete);
    }

    [Fact]
    public void Of_CopyNewerThanTheList_Stays()
    {
        var plan = RecipeCopyPlan.Of([Summary(1, version: 2)], new Dictionary<int, RecipeCopyInfo> { [1] = new(3, false) });

        Assert.Empty(plan.Fetch);
        Assert.Empty(plan.Delete);
    }

    [Theory]
    [InlineData("Soep", false, true)]
    [InlineData("Soep", true, false)]
    [InlineData(null, false, false)]
    public void Of_TranslatedNameInTheList_FetchesACopyWithNoTranslation(string? translatedName, bool copyTranslated, bool fetched)
    {
        var plan = RecipeCopyPlan.Of([Summary(1, translatedName: translatedName)], new Dictionary<int, RecipeCopyInfo> { [1] = new(1, copyTranslated) });

        Assert.Equal(fetched, plan.Fetch.Contains(1));
    }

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
    public async Task GetAsync_NoCopy_IsNull()
    {
        Assert.Null(await _store.GetAsync(5));
        Assert.False(_store.IsBroken);
    }

    [Fact]
    public async Task GetAsync_DamagedCopy_IsNullAndTheStoreKeepsWorking()
    {
        await _backend.PutAsync(5, 1, false, "{not json");

        Assert.Null(await _store.GetAsync(5));

        Assert.False(_store.IsBroken);
        Assert.DoesNotContain(_log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal));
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
        Assert.Single(_log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal));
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
    public async Task ClearAsync_BrowserRefuses_SaysNothingToTheReport()
    {
        _backend.Failing = true;

        await _store.ClearAsync();

        Assert.DoesNotContain(_log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal));
    }
}

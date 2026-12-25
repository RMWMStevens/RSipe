using Microsoft.Extensions.Logging;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Photos;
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

    [Fact]
    public async Task PutAsync_Recipe_ComesBackWholeAndIsListed()
    {
        var recipe = RecipeKit.Details(5, version: 3, translated: new RecipeTranslated(null, RecipeKit.Details(5, name: "Soep"))) with { ContentStamp = 4 };

        await _store.PutAsync(recipe, _store.Epoch);

        Assert.Equal(recipe.Name, (await _store.GetAsync(5))!.Name);
        Assert.Equal("Soep", (await _store.GetAsync(5))!.Translated!.English!.Name);
        var listed = await _store.ListAsync();
        Assert.Equal(new RecipeCopyInfo(3, true, ContentStamp: 4), listed[5]);
    }

    [Fact]
    public async Task PutAsync_OlderAnswerAfterANewerOne_KeepsTheNewerCopy()
    {
        await _store.PutAsync(RecipeKit.Details(5, version: 3), _store.Epoch);

        await _store.PutAsync(RecipeKit.Details(5, version: 2), _store.Epoch);

        Assert.Equal(3, (await _store.GetAsync(5))!.Version);
    }

    [Fact]
    public async Task PutAsync_LowerVersionAfterAClear_IsKept()
    {
        await _store.PutAsync(RecipeKit.Details(5, version: 3), _store.Epoch);
        await _store.ClearAsync();

        await _store.PutAsync(RecipeKit.Details(5, version: 2), _store.Epoch);

        Assert.Equal(2, (await _store.GetAsync(5))!.Version);
    }

    [Fact]
    public async Task PutAsync_Recipe_KeepsTheSeasonsAndTheTags()
    {
        await _store.PutAsync(RecipeKit.Details(5) with
        {
            Seasons = RecipeSeasons.Summer | RecipeSeasons.Christmas,
            Style = RecipeStyle.Easy,
            Spice = RecipeSpice.Mild,
        }, _store.Epoch);

        var kept = await _store.GetAsync(5);
        Assert.Equal(RecipeSeasons.Summer | RecipeSeasons.Christmas, kept!.Seasons);
        Assert.Equal(RecipeStyle.Easy, kept.Style);
        Assert.Equal(RecipeSpice.Mild, kept.Spice);
    }

    [Fact]
    public async Task PutAsync_Recipe_KeepsThePackSizeOfALine()
    {
        var line = new RecipeIngredientLine(300, Unit.Gram, new IngredientName(1, "roomboter", null, "butter", null), null, null, false,
            Pack: new PackSize(250, Unit.Gram));

        await _store.PutAsync(RecipeKit.Details(5) with { Ingredients = [line] }, _store.Epoch);

        Assert.Equal(new PackSize(250, Unit.Gram), Assert.Single((await _store.GetAsync(5))!.Ingredients).Pack);
    }

    [Fact]
    public async Task PutAsync_Recipe_KeepsTheDaysFreshOfALine()
    {
        var line = new RecipeIngredientLine(300, Unit.Gram, new IngredientName(1, "zalmfilet", null, "salmon fillet", null), null, null, false,
            DaysFresh: 1);

        await _store.PutAsync(RecipeKit.Details(5) with { Ingredients = [line] }, _store.Epoch);

        Assert.Equal(1, Assert.Single((await _store.GetAsync(5))!.Ingredients).DaysFresh);
    }

    [Fact]
    public async Task PutAsync_RecipeWithNotes_KeepsThemAndListsTheirStamp()
    {
        // Times this late make the sum of three wrap, so the stamp comes out negative.
        var late = new DateTime(9999, 1, 1);
        var notes = new[]
        {
            new PersonalNote(null, "Less salt", false, late), new PersonalNote("Bas", "More", true, late), new PersonalNote("Dirk", "Stir", true, late),
        };

        await _store.PutAsync(RecipeKit.Details(5) with { Notes = notes }, _store.Epoch);

        Assert.Equal(notes, (await _store.GetAsync(5))!.Notes);
        var stamp = (await _store.ListAsync())[5].NotesStamp;
        Assert.Equal(PersonalNoteRules.Stamp(notes), stamp);
        Assert.True(stamp < 0);
    }

    [Fact]
    public async Task ListAsync_CopyOfAnotherFormat_CountsAsOlderThanAnyVersion()
    {
        await _backend.PutAsync(5, 9, true, RecipeCopyStore.Format + 1, "", "", 2, 0, "{}");

        var listed = await _store.ListAsync();

        Assert.Equal(new RecipeCopyInfo(-1, false), listed[5]);
    }

    [Fact]
    public async Task GetAsync_CopyOfAnotherFormat_IsNull()
    {
        var json = System.Text.Json.JsonSerializer.Serialize(RecipeKit.Details(5), RSipe.Lib.RSipeJsonContext.Default.RecipeDetails);
        await _backend.PutAsync(5, 9, false, RecipeCopyStore.Format + 1, "", "", 0, 0, json);

        Assert.Null(await _store.GetAsync(5));

        // Not damaged and not a refusal: the copy stays for the next sync to replace.
        Assert.False(_store.IsBroken);
        Assert.Equal([5], _backend.Ids);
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
        await _backend.PutAsync(5, 1, false, RecipeCopyStore.Format, "", "", 0, 0, "{not json");

        Assert.Null(await _store.GetAsync(5));

        Assert.False(_store.IsBroken);
        Assert.Empty(_backend.Ids);
        Assert.Empty(_backend.Reports);
    }

    [Fact]
    public async Task RemoveAsync_Copy_GoesAndTheOthersStay()
    {
        await _store.PutAsync(RecipeKit.Details(1), _store.Epoch);
        await _store.PutAsync(RecipeKit.Details(2), _store.Epoch);

        await _store.RemoveAsync(1);

        Assert.Equal([2], _backend.Ids);
    }

    [Fact]
    public async Task ClearAsync_Copies_AllGoAndAnOlderJobWritesNothingMore()
    {
        var epoch = _store.Epoch;
        await _store.PutAsync(RecipeKit.Details(1), epoch);

        await _store.ClearAsync();
        await _store.PutAsync(RecipeKit.Details(2), epoch);

        Assert.Empty(_backend.Ids);
    }

    [Fact]
    public async Task PutAsync_BrowserRefuses_ReportsOnceAndLaterCallsDoNothing()
    {
        _backend.Failing = true;

        await _store.PutAsync(RecipeKit.Details(1), _store.Epoch);
        var callsAfterTheFirst = _backend.Calls;
        await _store.PutAsync(RecipeKit.Details(2), _store.Epoch);
        Assert.Empty(_backend.Ids);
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
        await _store.PutAsync(RecipeKit.Details(1, version: 1), _store.Epoch);
        _backend.Failing = true;
        await _store.PutAsync(RecipeKit.Details(1, version: 2, name: "Changed"), _store.Epoch);
        _backend.Failing = false;

        Assert.Equal("Soup", (await new RecipeCopyStore(_backend, new LoggerFactory().CreateLogger<RecipeCopyStore>()).GetAsync(1))!.Name);
    }

    [Fact]
    public async Task ClearAsync_BrowserRefuses_ReportsOnceAndNoCopyIsReadAfterIt()
    {
        await _store.PutAsync(RecipeKit.Details(3, name: "Ann's secret draft"), _store.Epoch);
        _backend.Failing = true;

        await _store.ClearAsync();
        _backend.Failing = false;

        Assert.True(_store.IsBroken);
        Assert.Single(_backend.Reports);
        Assert.Null(await _store.GetAsync(3));
    }

    [Fact]
    public async Task PutAsync_RecipeWithPhotos_ListsTheirNames()
    {
        await _store.PutAsync(RecipeKit.Details(5) with { DishPhoto = Photo("dishdishdishdishdishdi"), BoxPhoto = Photo("boxboxboxboxboxboxbox") }, _store.Epoch);
        await _store.PutAsync(RecipeKit.Details(6), _store.Epoch);

        var listed = await _store.ListAsync();

        Assert.Equal(new RecipeCopyInfo(1, false, "dishdishdishdishdishdi", "boxboxboxboxboxboxbox"), listed[5]);
        Assert.Equal(new RecipeCopyInfo(1, false), listed[6]);
    }

    private static PhotoInfo Photo(string name) => new(name, 1600, 1200, 320, 240);

    [Theory]
    [InlineData(200, PhotoKeep.Kept)]
    [InlineData(404, PhotoKeep.Gone)]
    [InlineData(401, PhotoKeep.SignedOut)]
    [InlineData(403, PhotoKeep.Stop)]
    [InlineData(503, PhotoKeep.Stop)]
    [InlineData(0, PhotoKeep.Stop)]
    public async Task KeepPhotoAsync_Status_SaysWhetherToGoOn(int status, PhotoKeep expected)
    {
        _backend.PhotoStatus = status;

        Assert.Equal(expected, await _store.KeepPhotoAsync("/api/v1/recipes/1/photos/a", _store.Epoch));
        Assert.Equal(status == 200 ? ["/api/v1/recipes/1/photos/a"] : [], await _store.ListPhotosAsync());
    }

    [Fact]
    public async Task KeepPhotoAsync_ClearedSinceTheEpochWasRead_CallsNothing()
    {
        var epoch = _store.Epoch;
        await _store.ClearAsync();

        Assert.Equal(PhotoKeep.Stop, await _store.KeepPhotoAsync("/api/v1/recipes/1/photos/a", epoch));
        Assert.Empty(_backend.PhotoCalls);
    }

    [Fact]
    public async Task ClearAsync_PhotosAreKeptToo_AllGo()
    {
        await _store.KeepPhotoAsync("/api/v1/recipes/1/photos/a", _store.Epoch);

        await _store.ClearAsync();

        Assert.Empty(_backend.Photos);
    }

    [Fact]
    public async Task ClearAsync_PhotosCantBeCleared_StopsOnlyThePhotosAndStillClearsTheCopies()
    {
        await _store.PutAsync(RecipeKit.Details(1), _store.Epoch);
        _backend.PhotosFailing = true;

        await _store.ClearAsync();

        Assert.True(_store.PhotosBroken);
        Assert.False(_store.IsBroken);
        Assert.Empty(_backend.Ids);
        Assert.Single(_backend.Reports);
        Assert.Contains("photos", _backend.Reports[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task KeepPhotoAsync_BrowserRefuses_ReportsOnceStopsThePhotosAndKeepsTheTextCopies()
    {
        await _store.PutAsync(RecipeKit.Details(1), _store.Epoch);
        _backend.PhotosFailing = true;

        Assert.Equal(PhotoKeep.Stop, await _store.KeepPhotoAsync("/api/v1/recipes/1/photos/a", _store.Epoch));
        Assert.Equal(PhotoKeep.Stop, await _store.KeepPhotoAsync("/api/v1/recipes/1/photos/b", _store.Epoch));
        Assert.Empty(await _store.ListPhotosAsync());
        await _store.RemovePhotoAsync("/api/v1/recipes/1/photos/a");

        Assert.True(_store.PhotosBroken);
        Assert.False(_store.IsBroken);
        Assert.Single(_backend.Reports);
        Assert.Contains("photos", _backend.Reports[0], StringComparison.Ordinal);
        Assert.Equal("Soup", (await _store.GetAsync(1))!.Name);
        Assert.DoesNotContain(_log.Lines, line => line.StartsWith("Critical", StringComparison.Ordinal));
    }

    [Fact]
    public async Task KeepPhotoAsync_TextCopiesBroken_KeepsNoPhoto()
    {
        _backend.Failing = true;
        await _store.PutAsync(RecipeKit.Details(1), _store.Epoch);
        _backend.Failing = false;

        Assert.Equal(PhotoKeep.Stop, await _store.KeepPhotoAsync("/api/v1/recipes/1/photos/a", _store.Epoch));
        Assert.Empty(_backend.PhotoCalls);
    }
}

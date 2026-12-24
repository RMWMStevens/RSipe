using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Accounts;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The sync of the offline copies with the start screen's list, and what a page gets when the API can't be reached.</summary>
public sealed class RecipeCopiesTests : RecipeCopiesBase
{
    [Fact]
    public async Task SyncAsync_FirstStart_KeepsACopyOfEachRecipeOnTheList()
    {
        ServerHolds((1, 1), (2, 1), (3, 5));

        await _copies.SyncAsync();

        Assert.Equal([1, 2, 3], _backend.Ids);
        Assert.Equal(3, _api.Fetched.Count);
    }

    [Fact]
    public async Task SyncAsync_SecondRun_FetchesNothingAndAChangedVersionFetchesOne()
    {
        ServerHolds((1, 1), (2, 1));
        await _copies.SyncAsync();
        _api.Fetched.Clear();

        await _copies.SyncAsync();
        Assert.Empty(_api.Fetched);

        ServerHolds((1, 1), (2, 2));
        await _copies.SyncAsync();

        Assert.Equal([2], _api.Fetched);
        Assert.Equal(2, (await _store.ListAsync())[2].Version);
    }

    [Fact]
    public async Task SyncAsync_RecipeLeftTheList_DeletesItsCopy()
    {
        ServerHolds((1, 1), (2, 1));
        await _copies.SyncAsync();

        _list.Update([Summary(1)]);
        await _copies.SyncAsync();

        Assert.Equal([1], _backend.Ids);
    }

    [Fact]
    public async Task SyncAsync_ListNotFreshYet_DoesNothing()
    {
        // The list kept on the device is not the server's answer: no call, no delete.
        await _backend.PutAsync(9, 1, false, RecipeCopyStore.Format, "", "", 0, 0, "{}");
        var cached = new FakeStorage();
        cached.Set("rsipe.recipes", RecipeListText.Encode([Summary(1)]));
        var list = new RecipeListStore(cached);
        list.ReadCache();
        var copies = CopiesWith(list);

        await copies.SyncAsync();

        Assert.Empty(_api.Fetched);
        Assert.Equal([9], _backend.Ids);
    }

    [Fact]
    public async Task SyncAsync_ApiFails_StopsAtTheFirstFailedCall()
    {
        ServerHolds((1, 1), (2, 1), (3, 1), (4, 1), (5, 1), (6, 1));
        _api.Mode = ApiMode.Offline;

        await _copies.SyncAsync();

        // Three calls run at once; the others never start.
        Assert.True(_api.Calls <= 3);
        Assert.Empty(_backend.Ids);
    }

    [Fact]
    public async Task SyncAsync_SignedOutDuringTheRun_WritesNothingAfterTheClear()
    {
        ServerHolds((1, 1), (2, 1), (3, 1));
        _api.OnFirstCall = () => _store.ClearAsync().GetAwaiter().GetResult();

        await _copies.SyncAsync();

        Assert.Empty(_backend.Ids);
    }

    [Fact]
    public async Task SyncAsync_ApiAnswers401_EndsTheSessionAndClearsTheCopies()
    {
        ServerHolds((1, 1), (2, 1), (3, 1), (4, 1));
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        // Recipe 1 has a current copy, so the sync fetches only the others.
        await _store.PutAsync(RecipeKit.Details(1), _store.Epoch);
        var epoch = _store.Epoch;
        _api.Mode = ApiMode.SignedOut;

        await _copies.SyncAsync();

        Assert.Equal(AccountState.SignedOut, _account.State);
        Assert.Equal(epoch + 1, _store.Epoch);
        Assert.Empty(_backend.Ids);
        Assert.Empty(_backend.PhotoCalls);
    }

    [Fact]
    public async Task SyncAsync_ApiAnswers401WithNobodySignedIn_ChangesNothing()
    {
        ServerHolds((1, 1));
        _api.Mode = ApiMode.SignedOut;

        await _copies.SyncAsync();

        Assert.Equal(AccountState.Unknown, _account.State);
        Assert.Equal(0, _store.Epoch);
    }

    [Fact]
    public async Task SyncAsync_BrowserRefuses_KeepsTheAppWorkingOnline()
    {
        ServerHolds((1, 1), (2, 1));
        _backend.Failing = true;

        await _copies.SyncAsync();
        var online = await _copies.GetAsync(1);

        Assert.True(_store.IsBroken);
        Assert.Equal(ApiOutcome.Ok, online.Outcome);
        Assert.False(online.FromCopy);
    }

    [Fact]
    public async Task GetAsync_ApiAnswers_GivesTheRecipeAndKeepsItWhenItIsOnTheList()
    {
        ServerHolds((1, 1));
        _api.Recipes[2] = RecipeKit.Details(2);

        var onList = await _copies.GetAsync(1);
        var notOnList = await _copies.GetAsync(2);
        // The copy is written after the page has its recipe.
        for (var wait = 0; wait < 1000 && _backend.Ids.Count == 0; wait++)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
        await Task.Delay(50, TestContext.Current.CancellationToken);

        Assert.False(onList.FromCopy);
        Assert.False(notOnList.FromCopy);
        Assert.Equal([1], _backend.Ids);
    }

    [Fact]
    public async Task GetAsync_HealthCheckSaysUnreachable_GivesTheCopyWithoutWaitingForTheCall()
    {
        ServerHolds((1, 1));
        await _copies.SyncAsync();
        _api.Fetched.Clear();
        var callsBefore = _api.Calls;
        _status.Unreachable = true;

        var result = await _copies.GetAsync(1);

        Assert.True(result.FromCopy);
        Assert.Equal(callsBefore, _api.Calls);
    }

    [Fact]
    public async Task GetAsync_HealthCheckSaysUnreachableAndNoCopy_TriesTheCall()
    {
        ServerHolds((1, 1));
        _status.Unreachable = true;

        var result = await _copies.GetAsync(1);

        Assert.False(result.FromCopy);
        Assert.Equal(ApiOutcome.Ok, result.Outcome);
    }

    [Fact]
    public async Task GetAsync_ApiCantBeReached_GivesTheCopyWithTheListsPinState()
    {
        ServerHolds((1, 1));
        await _copies.SyncAsync();
        _list.Change(1, listed => listed with { PinnedAt = DateTime.UtcNow });
        _api.Mode = ApiMode.Offline;

        var result = await _copies.GetAsync(1);

        Assert.Equal(ApiOutcome.Ok, result.Outcome);
        Assert.True(result.FromCopy);
        Assert.Equal("Soup", result.Value!.Name);
        Assert.True(result.Value.IsPinned);
    }

    [Fact]
    public async Task GetAsync_ServerUnavailable_GivesTheCopy()
    {
        ServerHolds((1, 1));
        await _copies.SyncAsync();
        _api.Mode = ApiMode.Unavailable;

        Assert.True((await _copies.GetAsync(1)).FromCopy);
    }

    [Fact]
    public async Task GetAsync_NoCopy_ShowsTheUsualFailure()
    {
        _api.Mode = ApiMode.Offline;

        var result = await _copies.GetAsync(7);

        Assert.Equal(ApiOutcome.Failed, result.Outcome);
        Assert.False(result.FromCopy);
    }

    [Theory]
    [InlineData(ApiMode.SignedOut, ApiOutcome.SignedOut)]
    [InlineData(ApiMode.NotFound, ApiOutcome.NotFound)]
    public async Task GetAsync_ApiAnswersNoOrGone_NeverGivesTheCopy(ApiMode mode, ApiOutcome expected)
    {
        ServerHolds((1, 1));
        await _copies.SyncAsync();
        _api.Mode = mode;

        var result = await _copies.GetAsync(1);

        Assert.Equal(expected, result.Outcome);
        Assert.False(result.FromCopy);
    }

    [Fact]
    public async Task RefreshAsync_AfterASave_ReplacesTheCopy()
    {
        ServerHolds((1, 1));
        await _copies.SyncAsync();
        _api.Recipes[1] = RecipeKit.Details(1, version: 2, name: "Saved");

        await _copies.RefreshAsync(1);
        _api.Mode = ApiMode.Offline;

        Assert.Equal("Saved", (await _copies.GetAsync(1)).Value!.Name);
    }

    [Fact]
    public async Task RefreshAsync_SavedAnswer_IsKeptWhenTheFetchFails_WithThePinTheNotesAndTheRatings()
    {
        ServerHolds((1, 1));
        _api.Recipes[1] = RecipeKit.Details(1) with { ReplacedIngredients = [new("Butter", "Margarine", null)], Notes = [Note("Less salt")], Ratings = Rated(4.5, 2) };
        await _copies.SyncAsync();
        _list.Change(1, listed => listed with { PinnedAt = DateTime.UtcNow });
        _api.Mode = ApiMode.Offline;

        await _copies.RefreshAsync(RecipeKit.Details(1, version: 2, name: "Saved"), _copies.Epoch);

        var copy = (await _copies.GetAsync(1)).Value!;
        Assert.Equal(("Saved", 2, true), (copy.Name, copy.Version, copy.IsPinned));
        Assert.Equal("Butter", Assert.Single(copy.ReplacedIngredients!).Was);
        Assert.Equal("Less salt", Assert.Single(copy.Notes!).Text);
        Assert.Equal((4.5, 2), (copy.Ratings!.WouldMakeAgainAverage, copy.Ratings.Count));
    }

    private static PersonalNote Note(string text) => new(null, text, false, new DateTime(2026, 12, 22, 12, 0, 0));

    private static RecipeRatingsView Rated(double average, int count) => new(average, count, null, null, null, []);

    [Theory]
    [InlineData(4.0, 2)]
    [InlineData(4.5, 3)]
    public async Task CurrentCopyAsync_TheListHasOtherRatings_GivesNothing(double average, int count)
    {
        _api.Recipes[1] = RecipeKit.Details(1, 3) with { Ratings = Rated(4.5, 2) };
        _list.Update([Summary(1, 3) with { RatingAverage = 4.5, RatingCount = 2 }]);
        await _copies.SyncAsync();
        Assert.NotNull(await _copies.CurrentCopyAsync(1));

        _list.Update([Summary(1, 3) with { RatingAverage = average, RatingCount = count }]);

        Assert.Null(await _copies.CurrentCopyAsync(1));
    }

    [Fact]
    public async Task KeepRatingsAsync_SetsTheRatingsOfTheCopyAndTheList_SoTheCopyStaysCurrent()
    {
        ServerHolds((1, 3));
        await _copies.SyncAsync();
        _list.Update([Summary(1, 3)]);

        await _copies.KeepRatingsAsync(1, Rated(5, 1));

        Assert.Equal(1, (await _copies.CurrentCopyAsync(1))!.Ratings!.Count);
        Assert.Equal((5.0, 1), (_list.Recipes![0].RatingAverage, _list.Recipes[0].RatingCount));

        await _copies.KeepRatingsAsync(1, null);

        Assert.Null((await _copies.CurrentCopyAsync(1))!.Ratings);
        Assert.Equal((null, 0), (_list.Recipes![0].RatingAverage, _list.Recipes[0].RatingCount));
    }

    [Fact]
    public async Task CurrentCopyAsync_TheListHasOtherNotes_GivesNothing_UntilTheNextSyncFetchesThem()
    {
        ServerHolds((1, 3));
        await _copies.SyncAsync();
        var note = Note("Less salt");
        _api.Recipes[1] = _api.Recipes[1] with { Notes = [note] };
        _list.Update([Summary(1, 3) with { NotesStamp = PersonalNoteRules.Stamp([note]) }]);

        Assert.Null(await _copies.CurrentCopyAsync(1));
        await _copies.SyncAsync();

        Assert.Equal([note], (await _copies.CurrentCopyAsync(1))!.Notes);
    }

    [Fact]
    public async Task KeepNotesAsync_SetsTheNotesOfTheKeptCopy_AndDoesNothingWithoutOne()
    {
        ServerHolds((1, 3));
        await _copies.SyncAsync();

        await _copies.KeepNotesAsync(1, [Note("Less salt")]);
        await _copies.KeepNotesAsync(2, [Note("No copy")]);

        Assert.Equal("Less salt", Assert.Single((await _store.GetAsync(1))!.Notes!).Text);
        Assert.Null(await _store.GetAsync(2));
    }

    [Fact]
    public async Task KeepNotesAsync_TheListTakesTheStamp_SoTheCopyStaysCurrent()
    {
        ServerHolds((1, 3));
        await _copies.SyncAsync();
        _list.Update([Summary(1, 3)]);

        await _copies.KeepNotesAsync(1, [Note("Less salt")]);

        Assert.Equal("Less salt", Assert.Single((await _copies.CurrentCopyAsync(1))!.Notes!).Text);
    }

    [Fact]
    public async Task SignedIn_AnotherMemberWithoutASignOut_ClearsTheCopiesAndTheRecipesInMemory()
    {
        ServerHolds((1, 3));
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        await _copies.SyncAsync();
        // Off the start screen the page open queues no background keep, so no write is in flight at the switch below.
        _list.Update([]);
        await _copies.GetAsync(1);

        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        Assert.NotNull(await _store.GetAsync(1));
        _account.SignedIn(new Me(8, "Bas", "bas@example.com", UserRole.Member));

        Assert.Null(await _store.GetAsync(1));
        Assert.Null(_copies.Remembered(1));
    }

    // An answer to a save has no translation and no notes, so it never replaces a copy of the same version.
    [Fact]
    public async Task RefreshAsync_SavedAnswer_LeavesACopyOfTheSameVersion()
    {
        ServerHolds((1, 2));
        await _copies.SyncAsync();
        _api.Mode = ApiMode.Offline;

        await _copies.RefreshAsync(RecipeKit.Details(1, version: 2, name: "Other"), _copies.Epoch);

        Assert.Equal("Soup", (await _copies.GetAsync(1)).Value!.Name);
    }

    [Fact]
    public async Task RefreshAsync_SavedAnswerAfterASignOut_KeepsNothing()
    {
        var epoch = _copies.Epoch;
        await _store.ClearAsync();

        await _copies.RefreshAsync(RecipeKit.Details(1), epoch);

        Assert.Null(await _store.GetAsync(1));
    }

    [Fact]
    public async Task GetAsync_ApiAnswers_KeepsTheRecipeInMemoryWithTheListsPinState()
    {
        ServerHolds((1, 1));
        Assert.Null(_copies.Remembered(1));

        await _copies.GetAsync(1);
        _list.Change(1, listed => listed with { PinnedAt = DateTime.UtcNow });

        var remembered = _copies.Remembered(1);
        Assert.Equal("Soup", remembered!.Name);
        Assert.True(remembered.IsPinned);
    }

    [Fact]
    public async Task GetAsync_ApiAnswersGone_DropsTheRecipeFromMemory()
    {
        ServerHolds((1, 1));
        await _copies.GetAsync(1);
        _api.Mode = ApiMode.NotFound;

        await _copies.GetAsync(1);

        Assert.Null(_copies.Remembered(1));
    }

    [Fact]
    public async Task RemoveAsync_DropsTheRecipeFromMemory()
    {
        ServerHolds((1, 1));
        await _copies.GetAsync(1);

        await _copies.RemoveAsync(1);

        Assert.Null(_copies.Remembered(1));
    }

    [Fact]
    public async Task RefreshAsync_AfterASave_ReplacesTheRecipeInMemory()
    {
        ServerHolds((1, 1));
        await _copies.GetAsync(1);
        _memory.Drop(1);
        _api.Recipes[1] = RecipeKit.Details(1, version: 2, name: "Saved");

        await _copies.RefreshAsync(1);

        Assert.Equal("Saved", _copies.Remembered(1)!.Name);
    }

    [Fact]
    public async Task CurrentCopyAsync_CopyMatchesTheFreshList_GivesTheCopy()
    {
        ServerHolds((1, 3));
        await _copies.SyncAsync();

        var copy = await _copies.CurrentCopyAsync(1);

        Assert.Equal("Soup", copy!.Name);
    }

    [Theory]
    [InlineData(4, 0)]
    [InlineData(3, 2)]
    public async Task CurrentCopyAsync_ListHasAnotherVersionOrStamp_GivesNothing(int version, int stamp)
    {
        ServerHolds((1, 3));
        await _copies.SyncAsync();
        _list.Update([Summary(1, version) with { ContentStamp = stamp }]);

        Assert.Null(await _copies.CurrentCopyAsync(1));
    }

    [Fact]
    public async Task CurrentCopyAsync_ListFromTheDeviceOnly_GivesNothing()
    {
        ServerHolds((1, 3));
        await _copies.SyncAsync();
        var cached = new FakeStorage();
        cached.Set("rsipe.recipes", RecipeListText.Encode([Summary(1, 3)]));
        var list = new RecipeListStore(cached);
        list.ReadCache();
        var copies = CopiesWith(list);

        Assert.Null(await copies.CurrentCopyAsync(1));
    }

    [Fact]
    public void IsSame_OnlyTheNameDiffers_IsTrue()
    {
        var shown = RecipeKit.Details(1, 2);

        Assert.True(RecipeCopies.IsSame(shown, shown with { Name = "Other name" }));
    }

    [Fact]
    public void IsSame_VersionStampTranslationOrNotesDiffer_IsFalse()
    {
        var shown = RecipeKit.Details(1, 2);

        Assert.False(RecipeCopies.IsSame(shown, shown with { Version = 3 }));
        Assert.False(RecipeCopies.IsSame(shown, shown with { ContentStamp = 1 }));
        Assert.False(RecipeCopies.IsSame(shown, shown with { Translated = new RecipeTranslated(null, shown) }));
        Assert.False(RecipeCopies.IsSame(shown with { ReplacedIngredients = [new IngredientReplaced("tomatoes", "tomato", null)] }, shown));
    }

    [Fact]
    public void IsSame_TheBasedOnLineDiffers_IsFalse()
    {
        var shown = RecipeKit.Details(1, 2) with { BasedOn = new RecipeBasedOn(5, "Satay", "Mia", "en") };

        Assert.True(RecipeCopies.IsSame(shown, shown with { BasedOn = new RecipeBasedOn(5, "Satay", "Mia", "en") }));
        Assert.False(RecipeCopies.IsSame(shown, shown with { BasedOn = new RecipeBasedOn(5, "Renamed", "Mia", "en") }));
        Assert.False(RecipeCopies.IsSame(shown, shown with { BasedOn = new RecipeBasedOn(null, "Satay", "Mia", "en") }));
    }

    [Fact]
    public async Task KeepClosedAsync_ClearsTheNotesOfTheKeptCopy_AndLeavesTheRest()
    {
        _api.Recipes[1] = RecipeKit.Details(1, 1) with { ReplacedIngredients = [new IngredientReplaced("tomatoes", "tomato", null)] };
        _list.Update([Summary(1)]);
        await _copies.SyncAsync();
        Assert.NotNull((await _store.GetAsync(1))!.ReplacedIngredients);

        await _copies.KeepClosedAsync(1);

        var copy = (await _store.GetAsync(1))!;
        Assert.Null(copy.ReplacedIngredients);
        Assert.Equal(1, copy.Version);
    }

    [Fact]
    public void KeepsShown_CopyOrFailedCallOrSameRecipe_IsTrue_ElseFalse()
    {
        var shown = RecipeKit.Details(1, 2);

        static ApiResult<RecipeDetails> Answer(ApiOutcome outcome, RecipeDetails? value = null, bool fromCopy = false) => new(outcome, value, [], FromCopy: fromCopy);

        Assert.True(RecipeCopies.KeepsShown(shown, Answer(ApiOutcome.Ok, shown)));
        Assert.True(RecipeCopies.KeepsShown(shown, Answer(ApiOutcome.Ok, shown with { Version = 3 }, fromCopy: true)));
        Assert.True(RecipeCopies.KeepsShown(shown, Answer(ApiOutcome.Failed)));
        Assert.True(RecipeCopies.KeepsShown(shown, Answer(ApiOutcome.Unavailable)));
        Assert.False(RecipeCopies.KeepsShown(shown, Answer(ApiOutcome.NotFound)));
        Assert.False(RecipeCopies.KeepsShown(shown, Answer(ApiOutcome.Ok, shown with { Version = 3 })));
    }

}

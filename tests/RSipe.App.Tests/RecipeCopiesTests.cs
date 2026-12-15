using System.Net;
using System.Net.Http.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;
using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;

namespace RSipe.App.Tests;

/// <summary>The sync of the offline copies with the start screen's list, and what a page gets when the API can't be reached.</summary>
public sealed class RecipeCopiesTests
{
    private readonly FakeRecipeCopies _backend = new();
    private readonly Api _api = new();
    private readonly FakeStatus _status = new();
    private readonly RecipeListStore _list = new(new FakeStorage());
    private readonly RecipeMemory _memory = new();
    private readonly RecipeCopyStore _store;
    private readonly RecipeCopies _copies;

    public RecipeCopiesTests()
    {
        _store = new RecipeCopyStore(_backend, NullLogger<RecipeCopyStore>.Instance);
        var http = new HttpClient(_api) { BaseAddress = new Uri("http://localhost") };
        _copies = new RecipeCopies(new RecipeApi(http, NullLogger<RecipeApi>.Instance, _memory), _store, _list, _status, _memory);
    }

    // The health check's verdict, set by a test.
    private sealed class FakeStatus() : ApiStatus(null!, null!, null!, NullLogger<ApiStatus>.Instance)
    {
        public bool Unreachable { get; set; }

        public override bool IsUnreachable => Unreachable;
    }

    private static RecipeSummary Summary(int id, int version = 1) =>
        new(id, $"Recipe {id}", RecipeTypes.Dinner, null, "Cook", false, true, Version: version);

    private void ServerHolds(params (int Id, int Version)[] recipes)
    {
        foreach (var (id, version) in recipes)
        {
            _api.Recipes[id] = RecipeCopyStoreTests.Details(id, version);
        }
        _list.Update([.. recipes.Select(recipe => Summary(recipe.Id, recipe.Version))]);
    }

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
        await _backend.PutAsync(9, 1, false, RecipeCopyStore.Format, "", "", 0, "{}");
        var cached = new FakeStorage();
        cached.Set("rsipe.recipes", RecipeListText.Encode([Summary(1)]));
        var list = new RecipeListStore(cached);
        list.ReadCache();
        var copies = new RecipeCopies(new RecipeApi(new HttpClient(_api) { BaseAddress = new Uri("http://localhost") }, NullLogger<RecipeApi>.Instance, _memory), _store, list, _status, _memory);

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
        _api.Recipes[2] = RecipeCopyStoreTests.Details(2);

        var onList = await _copies.GetAsync(1);
        var notOnList = await _copies.GetAsync(2);
        // The copy is written after the page has its recipe.
        for (var wait = 0; wait < 200 && _backend.Ids.Count == 0; wait++)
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
        _api.Recipes[1] = RecipeCopyStoreTests.Details(1, version: 2, name: "Saved");

        await _copies.RefreshAsync(1);
        _api.Mode = ApiMode.Offline;

        Assert.Equal("Saved", (await _copies.GetAsync(1)).Value!.Name);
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
        _api.Recipes[1] = RecipeCopyStoreTests.Details(1, version: 2, name: "Saved");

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
        var copies = new RecipeCopies(new RecipeApi(new HttpClient(_api) { BaseAddress = new Uri("http://localhost") }, NullLogger<RecipeApi>.Instance, _memory), _store, list, _status, _memory);

        Assert.Null(await copies.CurrentCopyAsync(1));
    }

    [Fact]
    public void IsSame_OnlyTheNameDiffers_IsTrue()
    {
        var shown = RecipeCopyStoreTests.Details(1, 2);

        Assert.True(RecipeCopies.IsSame(shown, shown with { Name = "Other name" }));
    }

    [Fact]
    public void IsSame_VersionStampOrTranslationDiffers_IsFalse()
    {
        var shown = RecipeCopyStoreTests.Details(1, 2);

        Assert.False(RecipeCopies.IsSame(shown, shown with { Version = 3 }));
        Assert.False(RecipeCopies.IsSame(shown, shown with { ContentStamp = 1 }));
        Assert.False(RecipeCopies.IsSame(shown, shown with { Translated = new RecipeTranslated(null, shown) }));
    }

    [Fact]
    public void KeepsShown_CopyOrFailedCallOrSameRecipe_IsTrue_ElseFalse()
    {
        var shown = RecipeCopyStoreTests.Details(1, 2);

        static ApiResult<RecipeDetails> Answer(ApiOutcome outcome, RecipeDetails? value = null, bool fromCopy = false) => new(outcome, value, [], FromCopy: fromCopy);

        Assert.True(RecipeCopies.KeepsShown(shown, Answer(ApiOutcome.Ok, shown)));
        Assert.True(RecipeCopies.KeepsShown(shown, Answer(ApiOutcome.Ok, shown with { Version = 3 }, fromCopy: true)));
        Assert.True(RecipeCopies.KeepsShown(shown, Answer(ApiOutcome.Failed)));
        Assert.True(RecipeCopies.KeepsShown(shown, Answer(ApiOutcome.Unavailable)));
        Assert.False(RecipeCopies.KeepsShown(shown, Answer(ApiOutcome.NotFound)));
        Assert.False(RecipeCopies.KeepsShown(shown, Answer(ApiOutcome.Ok, shown with { Version = 3 })));
    }

    // A recipe on the server and on the list with a dish photo and a box photo, each when it has one.
    // A photo change raises the stamp and leaves the version alone.
    private void ServerHoldsPhotos(int id, string? dish, string? box = null, int version = 1, int stamp = 0)
    {
        _api.Recipes[id] = RecipeCopyStoreTests.Details(id, version) with
        {
            DishPhoto = dish is null ? null : new PhotoInfo(dish, 1600, 1200, 320, 240),
            BoxPhoto = box is null ? null : new PhotoInfo(box, 1600, 1200, 320, 240),
            ContentStamp = stamp,
        };
        var summary = Summary(id, version) with { PhotoName = box ?? dish, ContentStamp = stamp };
        _list.Update([.. (_list.Recipes ?? []).Where(listed => listed.Id != id), summary]);
    }

    private static string Path(int id, string name, bool small = false) => PhotoPaths.Image(id, name, small);

    [Fact]
    public async Task SyncAsync_RecipesWithPhotos_KeepsSmallAndLargeOfDishAndBoxAfterTheCopies()
    {
        ServerHoldsPhotos(1, "dish1", "box1");
        ServerHoldsPhotos(2, "dish2");
        ServerHoldsPhotos(3, null);

        await _copies.SyncAsync();

        Assert.Equal([1, 2, 3], _backend.Ids);
        Assert.Equal(
            [Path(1, "box1"), Path(1, "box1", true), Path(1, "dish1"), Path(1, "dish1", true), Path(2, "dish2"), Path(2, "dish2", true)],
            _backend.Photos.OrderBy(path => path, StringComparer.Ordinal).ToList());
        // The cards' small files come first.
        Assert.All(_backend.PhotoCalls.Take(3), path => Assert.EndsWith("/small", path, StringComparison.Ordinal));
    }

    [Fact]
    public async Task SyncAsync_PhotosAlreadyKept_FetchesNoPhotoAgain()
    {
        ServerHoldsPhotos(1, "dish1");
        await _copies.SyncAsync();
        _backend.PhotoCalls.Clear();

        await _copies.SyncAsync();

        Assert.Empty(_backend.PhotoCalls);
    }

    [Fact]
    public async Task SyncAsync_PhotoChanged_KeepsTheNewFilesAndDeletesTheOldOnes()
    {
        ServerHoldsPhotos(1, "old1");
        await _copies.SyncAsync();

        // A photo call does not change the version: only the stamp shows it.
        ServerHoldsPhotos(1, "new1", stamp: 1);
        await _copies.SyncAsync();

        Assert.Equal([Path(1, "new1"), Path(1, "new1", true)], _backend.Photos.OrderBy(path => path, StringComparer.Ordinal).ToList());
    }

    [Fact]
    public async Task SyncAsync_OnlyTheContentStampChanged_FetchesTheRecipeAgain()
    {
        ServerHoldsPhotos(1, "dish1");
        await _copies.SyncAsync();
        Assert.Equal(0, (await _store.ListAsync())[1].ContentStamp);

        // A contributed variation changed: the version and the photos are the same, the stamp is not.
        ServerHoldsPhotos(1, "dish1", stamp: 1);
        await _copies.SyncAsync();

        Assert.Equal(1, (await _store.ListAsync())[1].ContentStamp);
    }

    [Fact]
    public async Task SyncAsync_RecipeLeftTheList_DeletesItsPhotosToo()
    {
        ServerHoldsPhotos(1, "dish1");
        ServerHoldsPhotos(2, "dish2");
        await _copies.SyncAsync();

        _list.Update([Summary(1) with { PhotoName = "dish1" }]);
        await _copies.SyncAsync();

        Assert.Equal([Path(1, "dish1"), Path(1, "dish1", true)], _backend.Photos.OrderBy(path => path, StringComparer.Ordinal).ToList());
    }

    [Fact]
    public async Task SyncAsync_PhotoCallFails_StopsAtTheFirstPhotoAndKeepsTheCopies()
    {
        ServerHoldsPhotos(1, "dish1");
        ServerHoldsPhotos(2, "dish2");
        _backend.PhotoStatus = 0;

        await _copies.SyncAsync();

        Assert.Single(_backend.PhotoCalls);
        Assert.Equal([1, 2], _backend.Ids);
        Assert.Empty(_backend.Reports);
    }

    [Fact]
    public async Task SyncAsync_ApiFailsForTheCopies_KeepsNoPhoto()
    {
        ServerHoldsPhotos(1, "dish1");
        _api.Mode = ApiMode.Offline;

        await _copies.SyncAsync();

        Assert.Empty(_backend.PhotoCalls);
    }

    [Fact]
    public async Task SyncAsync_BrowserRefusesPhotos_ReportsOnceAndTheTextCopiesStillOpenOffline()
    {
        ServerHoldsPhotos(1, "dish1");
        ServerHoldsPhotos(2, "dish2");
        _backend.PhotosFailing = true;

        await _copies.SyncAsync();
        _api.Mode = ApiMode.Offline;
        var offline = await _copies.GetAsync(1);

        Assert.True(_store.PhotosBroken);
        Assert.False(_store.IsBroken);
        Assert.Single(_backend.Reports);
        Assert.True(offline.FromCopy);
    }

    [Fact]
    public async Task SyncAsync_CalledDuringThePhotos_StopsThePhotosAndRunsAgain()
    {
        ServerHoldsPhotos(1, "dish1");
        ServerHoldsPhotos(2, "dish2");
        var queued = Task.CompletedTask;
        // The first photo call: a pin asks for a sync while the photos run.
        _backend.OnPhotoCall = () =>
        {
            _backend.OnPhotoCall = null;
            queued = _copies.SyncAsync();
        };

        await _copies.SyncAsync();
        await queued;

        // The first run stopped after one photo, and the queued run started then; it kept the rest and fetched none twice.
        Assert.Equal([0, 1], _backend.FetchesAtEachList);
        Assert.Equal(4, _backend.Photos.Count);
        Assert.Equal(4, _backend.PhotoCalls.Distinct().Count());
    }

    [Fact]
    public async Task SyncAsync_SignedOutDuringThePhotos_KeepsNothingAfterTheClear()
    {
        ServerHoldsPhotos(1, "dish1");
        ServerHoldsPhotos(2, "dish2");
        _backend.OnPhotoCall = () => _store.ClearAsync().GetAwaiter().GetResult();

        await _copies.SyncAsync();

        Assert.Single(_backend.PhotoCalls);
        Assert.Empty(_backend.Photos);
        Assert.Empty(_backend.Ids);
    }

    public enum ApiMode { Online, Offline, Unavailable, SignedOut, NotFound }

    // The recipe API in memory: GET /api/v1/recipes/{id}.
    private sealed class Api : HttpMessageHandler
    {
        public Dictionary<int, RecipeDetails> Recipes { get; } = [];

        public List<int> Fetched { get; } = [];

        public ApiMode Mode { get; set; }

        public int Calls { get; private set; }

        public Action? OnFirstCall { get; set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Calls++;
            if (OnFirstCall is { } first)
            {
                OnFirstCall = null;
                first();
            }

            var id = int.Parse(request.RequestUri!.Segments[^1], System.Globalization.CultureInfo.InvariantCulture);
            switch (Mode)
            {
                case ApiMode.Offline:
                    throw new HttpRequestException("No connection.");
                case ApiMode.Unavailable:
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
                case ApiMode.SignedOut:
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.Unauthorized));
                case ApiMode.NotFound:
                    return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));
            }

            if (!Recipes.TryGetValue(id, out var recipe))
                return Task.FromResult(new HttpResponseMessage(HttpStatusCode.NotFound));

            Fetched.Add(id);
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = JsonContent.Create(recipe, RSipeJsonContext.Default.RecipeDetails) });
        }
    }
}

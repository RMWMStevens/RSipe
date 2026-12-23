using RSipe.App.Tests.Support;
using RSipe.Client.Services;
using RSipe.Lib.Accounts;
using RSipe.Lib.Photos;

namespace RSipe.App.Tests;

/// <summary>The sync of the offline copies' photos: which files it keeps, when it fetches them again and how it stops.</summary>
public sealed class RecipeCopyPhotosTests : RecipeCopiesBase
{
    // A recipe on the server and on the list with a dish photo and a box photo, each when it has one.
    // A photo change raises the stamp and leaves the version alone.
    private void ServerHoldsPhotos(int id, string? dish, string? box = null, int version = 1, int stamp = 0)
    {
        _api.Recipes[id] = RecipeKit.Details(id, version) with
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
    public async Task SyncAsync_PhotoAnswers401_EndsTheSessionAndClearsTheCopies()
    {
        ServerHoldsPhotos(1, "dish1");
        ServerHoldsPhotos(2, "dish2");
        _account.SignedIn(new Me(7, "Ann", "ann@example.com", UserRole.Member));
        _backend.PhotoStatus = 401;
        var epoch = _store.Epoch;

        await _copies.SyncAsync();

        Assert.Single(_backend.PhotoCalls);
        Assert.Equal(AccountState.SignedOut, _account.State);
        Assert.Equal(epoch + 1, _store.Epoch);
        Assert.Empty(_backend.Ids);
        Assert.Empty(_backend.Photos);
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
        // The clear queues behind the photo call in flight on the store's gate: capture it and await it after the sync,
        // not inside the callback, where blocking would deadlock.
        Task clear = Task.CompletedTask;
        _backend.OnPhotoCall = () => clear = _store.ClearAsync();

        await _copies.SyncAsync();
        await clear;

        Assert.Single(_backend.PhotoCalls);
        Assert.Empty(_backend.Photos);
        Assert.Empty(_backend.Ids);
    }
}

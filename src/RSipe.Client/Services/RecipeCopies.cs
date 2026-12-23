using System.Collections.Concurrent;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// Keeps a full copy of every recipe on the start screen on the device, and then their photos, and gives the recipe page,
/// cooking mode and the shopping list that copy when the API can't be reached (docs/features/offline-recipes.md). Scoped like
/// <see cref="RecipeApi"/>.
/// </summary>
/// <remarks>
/// Nothing here runs before the first render: the sync starts when the start screen has its fresh list, and a copy is
/// read only when the health check says the API is unreachable or a call failed, or by a page that shows a copy that
/// matches the fresh list while the API answers (<see cref="CurrentCopyAsync"/>). The photos are shown from the cache by the service worker, not by this class.
/// </remarks>
public sealed class RecipeCopies(
    RecipeApi recipes, RecipeCopyStore store, RecipeListStore list, ApiStatus status, RecipeMemory memory, AccountStore account, DeviceRecipeStore device)
{
    // How many recipes the sync fetches at once: quick enough for a first start, gentle on a small server.
    private const int FetchesAtOnce = 3;

    private bool _syncing;
    private bool _again;

    /// <summary>
    /// The recipe from the API; when the health check says the API is unreachable, or the call fails or the API is
    /// unavailable, and the device has a copy, that copy (<see cref="ApiResult{T}.FromCopy"/>), with the pin state of the list.
    /// A recipe on the start screen is kept as a copy each time the API gives it. Every other outcome (not signed in, not
    /// found, no rights) is the API's.
    /// </summary>
    public async Task<ApiResult<RecipeDetails>> GetAsync(int id)
    {
        // A negative id is a new recipe that only this device has. So is a save for a recipe that is gone from the server.
        var kept = device.Find(id);
        if (kept is not null && (id < 0 || kept.Problem == DeviceProblem.Gone))
            return new(ApiOutcome.Ok, DeviceView.Of(kept, account.Name), []);
        if (id < 0)
            return new(ApiOutcome.NotFound, null, []);

        // A network that hangs instead of failing would make the page wait for the call: the copy shows at once.
        if (status.IsUnreachable && await store.GetAsync(id) is { } known)
            return OfCopy(known);

        var epoch = store.Epoch;
        var generation = memory.Generation;
        var result = await recipes.GetAsync(id);
        switch (result.Outcome)
        {
            case ApiOutcome.Ok:
                memory.Put(result.Value!, generation);
                if (IsOnStartScreen(id))
                {
                    _ = KeepAsync(result.Value!, epoch);
                }
                return result with { Value = WithWaiting(result.Value!) };
            case ApiOutcome.Failed or ApiOutcome.Unavailable when await store.GetAsync(id) is { } copy:
                return OfCopy(copy);
            case ApiOutcome.NotFound or ApiOutcome.Forbidden:
                memory.Drop(id);
                // The recipe of a refused save is gone as well: what the member typed shows from the device.
                if (device.Find(id) is { IsUnsent: true, Problem: not DeviceProblem.None } stuck)
                {
                    stuck.Problem = DeviceProblem.Gone;
                    device.Put(stuck);
                    return new(ApiOutcome.Ok, DeviceView.Of(stuck, account.Name), []);
                }
                return result;
            default:
                return result;
        }
    }

    /// <summary>
    /// The recipe opened earlier in this app session, or <see langword="null"/>: a page shows it in its first render, then asks
    /// <see cref="GetAsync"/>. The pin state is the list's.
    /// </summary>
    public RecipeDetails? Remembered(int id) => memory.Get(id) is { } kept ? WithWaiting(WithListPin(kept)) : null;

    /// <summary>
    /// The offline copy of the recipe when the fresh list says it is current (same version, content stamp, notes stamp and ratings), or
    /// <see langword="null"/>: a page shows it at once while the API answers, as it does for a remembered recipe.
    /// </summary>
    public async Task<RecipeDetails?> CurrentCopyAsync(int id)
    {
        if (!list.IsFresh || list.Recipes?.FirstOrDefault(listed => listed.Id == id) is not { } summary || store.IsBroken)
            return null;

        return await store.GetAsync(id) is { } copy && copy.Version == summary.Version && copy.ContentStamp == summary.ContentStamp
            && PersonalNoteRules.Stamp(copy.Notes) == summary.NotesStamp && RatingsMatch(copy, summary)
            ? WithWaiting(WithListPin(copy))
            : null;
    }

    // A rating changes neither the version nor the content stamp, so the list's average and count say whether the copy's
    // ratings are current, as the notes stamp does for the notes.
    private static bool RatingsMatch(RecipeDetails copy, RecipeSummary summary) =>
        copy.Ratings is null
            ? summary.RatingAverage is null
            : copy.Ratings.WouldMakeAgainAverage == summary.RatingAverage && copy.Ratings.Count == summary.RatingCount;

    /// <summary>
    /// True when a page that shows <paramref name="shown"/> can keep it as it is for the server's <paramref name="answer"/>: same version,
    /// same content stamp, both with or both without translated copies, the same number of replaced-ingredient notes (closing a
    /// note, also on another device, does not change the stamp) and the same "Based on" line (a change to the original changes
    /// neither on the copy).
    /// </summary>
    public static bool IsSame(RecipeDetails shown, RecipeDetails answer) =>
        shown.Version == answer.Version && shown.ContentStamp == answer.ContentStamp && (shown.Translated is null) == (answer.Translated is null)
        && (shown.ReplacedIngredients?.Count ?? 0) == (answer.ReplacedIngredients?.Count ?? 0) && shown.BasedOn == answer.BasedOn;

    /// <summary>
    /// True when a page keeps the recipe it shows for this answer of <see cref="GetAsync"/>: the answer is a copy, the call failed
    /// or the API is unavailable (the page says so), or the answer is the same recipe (<see cref="IsSame"/>).
    /// </summary>
    public static bool KeepsShown(RecipeDetails shown, ApiResult<RecipeDetails> result) =>
        result.FromCopy || (result.Value is null ? result.Outcome is ApiOutcome.Failed or ApiOutcome.Unavailable : IsSame(shown, result.Value));

    /// <summary>
    /// Brings the copies in line with the list: fetches the copies that are missing or old, and deletes those of recipes
    /// that left the start screen. Does nothing until the list is fresh. A call while a sync runs makes it go once more.
    /// </summary>
    public async Task SyncAsync()
    {
        if (_syncing)
        {
            _again = true;
            return;
        }

        _syncing = true;
        try
        {
            do
            {
                _again = false;
                await SyncOnceAsync();
            }
            while (_again);
        }
        finally
        {
            _syncing = false;
        }
    }

    /// <summary>
    /// Which member's copies these are (<see cref="RecipeCopyStore.Epoch"/>): read before a save, publish or restore is sent, for
    /// <see cref="RefreshAsync(RecipeDetails, int)"/>.
    /// </summary>
    public int Epoch => store.Epoch;

    /// <summary>
    /// After a save, publish or restore: keeps the server's answer as the copy at once, so a connection that drops now leaves the saved
    /// version on the device, then fetches as <see cref="RefreshAsync(int)"/> does. Does nothing after a sign-out since <paramref name="epoch"/>.
    /// </summary>
    public async Task RefreshAsync(RecipeDetails saved, int epoch)
    {
        if (store.IsBroken || epoch != store.Epoch)
            return;

        // The answer to a save lacks the pin, the added mark, the replaced-ingredient notes, the personal notes, the ratings and the translation.
        // All but the last come from the list and the old copy; the translation belongs to the old text. A copy of this version or
        // a newer one holds more than the answer, so it stays.
        var copy = await store.GetAsync(saved.Id);
        if (copy is null || copy.Version < saved.Version)
        {
            await store.PutAsync(
                WithListPin(saved with { IsPinned = copy?.IsPinned ?? false, IsAdded = copy?.IsAdded ?? false, ReplacedIngredients = copy?.ReplacedIngredients, Notes = copy?.Notes, Ratings = copy?.Ratings }),
                epoch);
        }

        if (epoch == store.Epoch)
        {
            await RefreshAsync(saved.Id);
        }
    }

    /// <summary>Fetches the recipe and keeps it as its copy, after a save or a photo change on this device.</summary>
    public async Task RefreshAsync(int id)
    {
        if (store.IsBroken)
            return;

        var epoch = store.Epoch;
        var generation = memory.Generation;
        var result = await recipes.GetAsync(id);
        if (result.Outcome == ApiOutcome.Ok)
        {
            memory.Put(result.Value!, generation);
            await store.PutAsync(result.Value!, epoch);
        }
    }

    /// <summary>
    /// Sets <see cref="RecipeDetails.IsAdded"/> in the recipe's kept copy, once the API took the member's add or its removal: nothing
    /// else in the recipe differs, so it is not fetched again. Does nothing when there is no copy.
    /// </summary>
    public async Task KeepAddedAsync(int id, bool added)
    {
        if (store.IsBroken)
            return;

        var epoch = store.Epoch;
        if (await store.GetAsync(id) is { } copy && copy.IsAdded != added)
        {
            await store.PutAsync(copy with { IsAdded = added }, epoch);
        }
    }

    /// <summary>
    /// Clears the notes about replaced ingredients in the recipe's kept copy, once the API closed them: the copy shows no
    /// note on the next open. Does nothing when there is no copy.
    /// </summary>
    public async Task KeepClosedAsync(int id)
    {
        if (store.IsBroken)
            return;

        var epoch = store.Epoch;
        if (await store.GetAsync(id) is { ReplacedIngredients: { Count: > 0 } } copy)
        {
            await store.PutAsync(copy with { ReplacedIngredients = null }, epoch);
        }
    }

    /// <summary>
    /// Sets the notes in the recipe's kept copy and their stamp in the list, once the API took the member's save or removal:
    /// the answer holds them all. So the copy still shows at once (<see cref="CurrentCopyAsync"/>).
    /// </summary>
    public async Task KeepNotesAsync(int id, IReadOnlyList<PersonalNote> notes)
    {
        list.Change(id, listed => listed with { NotesStamp = PersonalNoteRules.Stamp(notes) });
        if (store.IsBroken)
            return;

        var epoch = store.Epoch;
        if (await store.GetAsync(id) is { } copy)
        {
            await store.PutAsync(copy with { Notes = notes }, epoch);
        }
    }

    /// <summary>
    /// Sets the ratings in the recipe's kept copy and their average and count in the list, once the API took the member's
    /// save or removal: the answer holds them all. So the copy still shows at once (<see cref="CurrentCopyAsync"/>).
    /// </summary>
    public async Task KeepRatingsAsync(int id, RecipeRatingsView? ratings)
    {
        list.Change(id, listed => listed with { RatingAverage = ratings?.WouldMakeAgainAverage, RatingCount = ratings?.Count ?? 0 });
        if (store.IsBroken)
            return;

        var epoch = store.Epoch;
        if (await store.GetAsync(id) is { } copy)
        {
            await store.PutAsync(copy with { Ratings = ratings }, epoch);
        }
    }

    /// <summary>Deletes the copy of a recipe that was deleted.</summary>
    public Task RemoveAsync(int id)
    {
        memory.Drop(id);
        return store.RemoveAsync(id);
    }

    // The pin state is the list's: a pin made after the copy was kept is on the list only.
    private ApiResult<RecipeDetails> OfCopy(RecipeDetails copy) => new(ApiOutcome.Ok, WithWaiting(WithListPin(copy)), [], FromCopy: true);

    // The member's save that waits is what they read, cook and shop with until it is sent. The copy and the memory stay the
    // server's.
    private RecipeDetails WithWaiting(RecipeDetails recipe) =>
        device.Find(recipe.Id) is { IsUnsent: true, Problem: not DeviceProblem.Gone } kept ? DeviceView.Over(recipe, kept) : recipe;

    private RecipeDetails WithListPin(RecipeDetails recipe) =>
        recipe with { IsPinned = list.Recipes?.FirstOrDefault(listed => listed.Id == recipe.Id)?.IsPinned ?? recipe.IsPinned };

    // After the page has its recipe: the JSON of a big recipe takes time to write.
    private async Task KeepAsync(RecipeDetails recipe, int epoch)
    {
        await Task.Yield();
        await store.PutAsync(recipe, epoch);
    }

    private bool IsOnStartScreen(int id) => list.Recipes?.Any(listed => listed.Id == id) == true;

    // After the copies: keeps the photos of the recipes on the list, one at a time, and deletes the others. Stops at the first
    // photo that can't be kept (a 404 is skipped: the API has dropped that photo), and when another sync is waiting: a pin should not wait for the photos of the last start.
    // A 401 on a photo ends the session, as one on a recipe does.
    private async Task KeepPhotosAsync(IReadOnlyList<RecipeSummary> listed, int epoch)
    {
        if (epoch != store.Epoch || store.IsBroken || store.PhotosBroken)
            return;

        var plan = PhotoCopyPlan.Of(listed, await store.ListAsync(), await store.ListPhotosAsync());
        if (epoch != store.Epoch || store.IsBroken || store.PhotosBroken)
            return;

        foreach (var path in plan.Delete)
        {
            await store.RemovePhotoAsync(path);
        }

        foreach (var path in plan.Fetch)
        {
            if (_again || epoch != store.Epoch || store.IsBroken || store.PhotosBroken)
                return;

            switch (await store.KeepPhotoAsync(path, epoch))
            {
                case PhotoKeep.Stop:
                    return;
                case PhotoKeep.SignedOut:
                    await account.SessionEndedAsync();
                    return;
            }
        }
    }

    private async Task SyncOnceAsync()
    {
        if (!list.IsFresh || list.Recipes is not { } listed || store.IsBroken)
            return;

        var epoch = store.Epoch;
        var plan = RecipeCopyPlan.Of(listed, await store.ListAsync());
        foreach (var id in plan.Delete)
        {
            await store.RemoveAsync(id);
        }

        var queue = new ConcurrentQueue<int>(plan.Fetch);
        var stopped = false;
        var signedOut = false;
        await Task.WhenAll(Enumerable.Range(0, FetchesAtOnce).Select(_ => WorkAsync()));

        // A 401 means the session ended, maybe in another tab: end it here too, so the copies are cleared and this tab
        // does not write a copy for a member who is signed out. Once, after the fetches have stopped.
        if (signedOut)
        {
            await account.SessionEndedAsync();
        }

        if (!stopped)
        {
            await KeepPhotosAsync(listed, epoch);
        }

        // Takes the next recipe until none is left, the member signed out, the browser refused or a call failed:
        // a failed call means the API is not there, so the others would fail too.
        async Task WorkAsync()
        {
            while (!stopped && epoch == store.Epoch && !store.IsBroken && queue.TryDequeue(out var id))
            {
                var result = await recipes.GetAsync(id);
                switch (result.Outcome)
                {
                    case ApiOutcome.Ok:
                        await store.PutAsync(result.Value!, epoch);
                        break;
                    case ApiOutcome.NotFound or ApiOutcome.Forbidden:
                        // Gone or hidden since the list: the next list drops it.
                        break;
                    case ApiOutcome.SignedOut:
                        signedOut = true;
                        stopped = true;
                        break;
                    default:
                        stopped = true;
                        break;
                }
            }
        }
    }
}

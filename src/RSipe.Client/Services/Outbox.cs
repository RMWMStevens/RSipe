using System.Text.Json;
using RSipe.Lib;
using RSipe.Lib.Photos;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// Sends every save of the editor: a save is kept on the device first, then sent, one at a time. What could not be sent
/// goes by itself, oldest first, when the connection is back.
/// </summary>
public sealed class Outbox(
    DeviceRecipeStore store,
    RecipeApi recipes,
    ImportJobApi importJobs,
    ImportApi imports,
    KeptIngredients kept,
    ApiStatus status,
    AccountStore account,
    RecipeEditor editor,
    RecipeListStore list,
    RecipeCopies copies,
    ShoppingStore shopping,
    CookingStore cooking,
    GuestRulesStore guestRules,
    StepTimerService timers,
    PendingPhotoStore photos,
    IPhotoFiles photoFiles,
    TimeProvider? time = null) : IDisposable
{
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    /// <summary>How long kept photos wait after the server's photo limit, so the same bytes are not uploaded again and again.</summary>
    public static readonly TimeSpan PhotoPause = TimeSpan.FromMinutes(15);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _disposed = new();
    // Its own gate: a photo upload has no time limit, and saves must not wait for it.
    private readonly SemaphoreSlim _photoGate = new(1, 1);
    private bool _photosAgain;
    // Set after a 429, whose answer to an upload holds no wait time, and after a photo that could not be read.
    private DateTimeOffset _photosPausedUntil;
    private bool _started;
    private bool _wasUnreachable;
    private bool _isConfirmed;
    private bool _retrying;
    private bool _reloadDue;
    private DateTimeOffset? _failedAt;
    // Set after the server refused a new recipe as one too many: new ones wait until then, edits still go.
    private DateTimeOffset _newPausedUntil;

    /// <summary>How long new recipes still wait after the server refused one as one too many, or <see langword="null"/>.</summary>
    public TimeSpan? NewRecipesWait => _newPausedUntil - _time.GetUtcNow() is var wait && wait > TimeSpan.Zero ? wait : null;

    /// <summary>Raised after a new recipe landed, with the negative id it had and its id on the server.</summary>
    public event Action<int, int>? Created;

    /// <summary>Raised after the list was loaded again, so the screen that shows it follows.</summary>
    public event Action? Reloaded;

    /// <summary>After the first render: sends what waits, and does so again each time the connection is back.</summary>
    public void Start()
    {
        if (_started)
            return;

        _started = true;
        _wasUnreachable = status.IsUnreachable;
        status.Changed += OnStatusChanged;
        account.Changed += OnAccountChanged;
        _isConfirmed = account.Me is not null;
        _ = ResumeAsync();
    }

    public void Dispose()
    {
        status.Changed -= OnStatusChanged;
        account.Changed -= OnAccountChanged;
        _disposed.Cancel();
    }

    // The server named the member, so what waits is known to be theirs.
    private void OnAccountChanged()
    {
        var was = _isConfirmed;
        _isConfirmed = account.Me is not null;
        // The limit counts per member, and the next one signed in may be another.
        if (!_isConfirmed)
        {
            _newPausedUntil = default;
        }

        if (_isConfirmed && !was)
        {
            _ = ResumeAsync();
        }
    }

    /// <summary>Keeps what was typed in the editor since the last call, so a reload or a closed app does not lose it.</summary>
    public void KeepTyping()
    {
        if (editor.Draft is not { } draft || !editor.Mark())
            return;

        var id = IdNow(editor.Id);
        var form = StoredForm.Of(draft);
        var recipe = store.Find(id)
            ?? new DeviceRecipe { Id = id, Form = form, Version = editor.Version, IsPublished = editor.IsPublished };
        recipe.Typed = form;
        // The new recipe being typed may be another one than last time, so its import job is the editor's, also when that is none.
        if (id == DeviceRecipe.Typing)
        {
            recipe.ImportJobId = editor.ImportJobId;
        }

        store.Put(recipe);
    }

    /// <summary>The member left the editor: typing that no save took goes. A save that waits stays.</summary>
    public void Discard(int? id)
    {
        if (store.Find(IdNow(id)) is not { } recipe)
            return;

        recipe.Typed = null;
        if (recipe.IsEmpty)
        {
            store.Remove(recipe.Id);
        }
        else
        {
            store.Put(recipe);
        }
    }

    /// <summary>
    /// Keeps a save on the device, to be sent. <paramref name="id"/> is the editor's: empty for a new recipe, which gets a
    /// negative id. Returns the id it is kept under.
    /// </summary>
    public int Keep(int? id, RecipeSave save, StoredForm form, int version, bool isPublished, int? importJobId)
    {
        var typed = id is null ? store.Find(DeviceRecipe.Typing) : null;
        var keptAs = id is null ? store.NextId() : IdNow(id);
        var recipe = store.Find(keptAs) ?? new DeviceRecipe { Id = keptAs, Form = form };
        if (typed is not null)
        {
            recipe.CreateKey = typed.CreateKey;
            store.Remove(DeviceRecipe.Typing);
        }

        recipe.Form = form;
        recipe.Typed = null;
        recipe.Queued = save with { Version = 0, CreateKey = null };
        recipe.Version = version;
        recipe.IsPublished = isPublished;
        recipe.Problem = DeviceProblem.None;
        recipe.Errors = [];
        recipe.QueuedAt = _time.GetUtcNow().UtcDateTime;
        recipe.ImportJobId ??= importJobId;
        store.Put(recipe);
        // The place holds positions of lines and steps, and the version does not change until the save lands.
        cooking.Remove(keptAs);
        return keptAs;
    }

    // The id a recipe goes by now: another tab may have sent a new one, which then has the server's id.
    private int IdNow(int? id) => id is { } given ? store.SentAs(given) ?? given : DeviceRecipe.Typing;

    /// <summary>
    /// Sends what waits for one recipe. <see cref="ApiOutcome.Ok"/> means nothing is left to send.
    /// <see cref="ApiOutcome.Unavailable"/> also stands for no connection.
    /// </summary>
    public async Task<ApiResult<RecipeDetails>> SendAsync(int id)
    {
        await _gate.WaitAsync();
        try
        {
            var result = await SendHeldAsync(id);
            if (result.Outcome is ApiOutcome.Failed or ApiOutcome.Unavailable or ApiOutcome.TooMany)
            {
                _ = RetryAsync();
            }
            else if (result.IsOk && photos.All.Count > 0)
            {
                _ = SendPhotosAsync();
            }

            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Runs a photo call once no kept photo is being sent, so an older photo can't land after it.
    /// </summary>
    public async Task<T> AfterPhotoSendsAsync<T>(Func<Task<T>> call)
    {
        await _photoGate.WaitAsync();
        try
        {
            return await call();
        }
        finally
        {
            _photoGate.Release();
            if (_photosAgain)
            {
                _ = SendPhotosAsync();
            }
        }
    }

    /// <summary>Drops the photo that waits for the recipe. One that is being sent lands first.</summary>
    public Task RemoveWaitingPhotoAsync(int recipeId) =>
        // With none kept there is nothing to wait for: a save must not wait for another recipe's upload.
        photos.All.All(photo => photo.RecipeId != recipeId)
            ? Task.CompletedTask
            : AfterPhotoSendsAsync(async () =>
            {
                await photos.RemoveAsync(recipeId);
                return true;
            });

    /// <summary>
    /// Sends the signed-in member's kept photos, each once its recipe is on the server and no save of it waits. A photo that
    /// gets no answer is tried again with the next retry; after a 429, or a photo the browser can't read, the next run is
    /// <see cref="PhotoPause"/> later.
    /// </summary>
    public async Task SendPhotosAsync()
    {
        if (!await _photoGate.WaitAsync(0))
        {
            // The run that holds the gate goes once more: this photo may have been kept after it looked.
            _photosAgain = true;
            return;
        }

        try
        {
            var sent = false;
            try
            {
                do
                {
                    _photosAgain = false;
                    sent |= await SendPhotosHeldAsync();
                }
                while (_photosAgain);
            }
            finally
            {
                _photoGate.Release();
            }

            // Outside the gate: the editor's photo calls and newly kept photos don't wait for the list and the copies.
            if (sent)
            {
                await ReloadAsync();
            }
        }
        catch (Exception exception)
        {
            // Mostly runs in the background, so nobody awaits it: an unexpected error is reported instead of lost.
            ClientErrorLogger.ReportHandled($"Sending a kept photo failed unexpectedly: {exception.Message}", exception.ToString());
        }
    }

    // Returns true when a photo landed.
    private async Task<bool> SendPhotosHeldAsync()
    {
        var sent = false;
        if (_time.GetUtcNow() < _photosPausedUntil)
            return sent;

        foreach (var photo in photos.All.ToList())
        {
            if (status.IsUnreachable || (account.Me is null && !account.IsOff))
                break;

            // The new recipe landed while its photo was being kept: the photo still has the id from before.
            if (photo.RecipeId < 0 && store.SentAs(photo.RecipeId) is { } sentAs)
            {
                photos.Move(photo.RecipeId, sentAs);
            }

            // The recipe goes first. A negative id is not on the server yet.
            if (photo.Refused || photo.Member != (account.MemberId ?? 0) || photo.RecipeId < 0 || store.Find(photo.RecipeId) is { IsUnsent: true })
                continue;

            (string Handle, string PreviewUrl)? file;
            try
            {
                file = await photos.OpenAsync(photo);
            }
            catch (Exception exception)
            {
                // A read that fails says nothing about the photo: it stays for a later try.
                ClientErrorLogger.ReportHandled($"Reading a kept photo failed: {exception.Message}", exception.ToString());
                // The others still go in this run; this one is tried again after the pause.
                PausePhotos();
                continue;
            }

            if (file is not { } open)
            {
                await photos.RemoveKeyAsync(photo.Key);
                continue;
            }

            var result = await recipes.PutPhotoAsync(photo.RecipeId, PhotoKind.Dish, open.Handle, photoFiles.UploadAsync);
            switch (result.Outcome)
            {
                case ApiOutcome.Ok:
                    // Before the removal, which makes the pages draw again.
                    if (editor.Holds(photo.RecipeId))
                    {
                        editor.Dish.SetCurrent(result.Value);
                    }

                    await photos.RemoveKeyAsync(photo.Key);
                    _ = copies.RefreshAsync(photo.RecipeId);
                    sent = true;
                    break;
                case ApiOutcome.Invalid or ApiOutcome.TooLarge:
                    photos.Refuse(photo.Key);
                    break;
                case ApiOutcome.NotFound or ApiOutcome.Forbidden:
                    await photos.RemoveKeyAsync(photo.Key);
                    break;
                case ApiOutcome.SignedOut:
                    await account.SessionEndedAsync();
                    return sent;
                case ApiOutcome.TooMany:
                    PausePhotos();
                    return sent;
                default:
                    _failedAt = _time.GetUtcNow();
                    _ = RetryAsync();
                    return sent;
            }
        }

        return sent;
    }

    private void PausePhotos()
    {
        _photosPausedUntil = _time.GetUtcNow() + PhotoPause;
        _ = RetryAsync();
    }

    /// <summary>
    /// The member chose "Keep mine" for a recipe that changed on another device: the save that waits goes over the server's
    /// version. It is refused again when the recipe changes once more in between.
    /// </summary>
    public async Task<ApiResult<RecipeDetails>> KeepMineAsync(int id)
    {
        await _gate.WaitAsync();
        try
        {
            var rebased = await RebaseAsync(id);
            if (!rebased.IsOk)
                return rebased;
        }
        finally
        {
            _gate.Release();
        }

        return await SendAsync(id);
    }

    /// <summary>The member chose "Keep the other": the save on this device is dropped, and the server's version stands.</summary>
    public async Task KeepOtherAsync(int id)
    {
        await _gate.WaitAsync();
        try
        {
            if (store.Find(id) is not { Problem: DeviceProblem.Changed })
                return;

            store.Remove(id);
            // The editor would else go on with the dropped version on a later visit.
            if (editor.Holds(id))
            {
                editor.Close();
            }

            // A photo picked with that change goes with it.
            await photos.RemoveAsync(id);
        }
        finally
        {
            _gate.Release();
        }

        _ = copies.RefreshAsync(id);
    }

    // Puts the refused save on the server's version, read from the server and never from a copy.
    private async Task<ApiResult<RecipeDetails>> RebaseAsync(int id)
    {
        if (store.Find(id) is not { Problem: DeviceProblem.Changed })
            return Answer(ApiOutcome.Ok);

        var server = await recipes.GetAsync(id);
        if (server.Outcome == ApiOutcome.SignedOut)
        {
            await account.SessionEndedAsync();
        }

        if (store.Find(id) is not { } recipe)
            return server;

        switch (server.Outcome)
        {
            case ApiOutcome.Ok:
                recipe.Version = server.Value!.Version;
                recipe.IsPublished = !server.Value.IsDraft;
                recipe.Problem = DeviceProblem.None;
                recipe.Errors = [];
                // An open editor saves on the server's version too, or its next save is refused as changed elsewhere.
                editor.Landed(id, server.Value, server.Value.Version);
                break;
            case ApiOutcome.NotFound or ApiOutcome.Forbidden:
                recipe.Problem = DeviceProblem.Gone;
                break;
            default:
                return server;
        }

        store.Put(recipe);
        return server;
    }

    /// <summary>
    /// Sends everything that waits, oldest first, once the server said who is signed in (or login is off): the session may be
    /// another member's than the one on the device. Returns true when something landed.
    /// </summary>
    public async Task<bool> SendAllAsync()
    {
        if (account.Me is null && !account.IsOff)
            return false;

        List<int> waiting;
        await _gate.WaitAsync();
        try
        {
            // A reconnect must not snapshot the store while a landed save is being cleaned up.
            waiting = store.All.Where(recipe => recipe.IsWaiting).OrderBy(recipe => recipe.QueuedAt).Select(recipe => recipe.Id).ToList();
        }
        finally
        {
            _gate.Release();
        }

        var landed = false;
        foreach (var id in waiting)
        {
            var result = await SendAsync(id);
            landed |= result.IsOk;
            // A new recipe that was one too many holds back no edit of another.
            if (result.Outcome is ApiOutcome.SignedOut or ApiOutcome.Unavailable || (result.Outcome == ApiOutcome.TooMany && id >= 0))
                break;
        }

        return landed;
    }

    private async Task<ApiResult<RecipeDetails>> SendHeldAsync(int id)
    {
        id = IdNow(id);
        var last = Answer(ApiOutcome.Ok);
        while (store.Find(id) is { IsWaiting: true } recipe)
        {
            if (status.IsUnreachable)
                return Answer(ApiOutcome.Unavailable);

            if (id < 0 && NewRecipesWait is { } wait)
                return Answer(ApiOutcome.TooMany) with { RetryAfter = wait };

            var resent = recipe.Unanswered is not null;
            var body = recipe.Unanswered ?? recipe.Queued! with { Version = recipe.Version, CreateKey = id < 0 ? recipe.CreateKey : null };
            // Kept before the call: an app that closes during it then knows the call may have landed.
            recipe.Unanswered = body;
            store.Put(recipe);
            // Before the call: a sign-out during it must keep nothing of this member in the copies.
            var epoch = copies.Epoch;
            var result = id < 0 ? await recipes.CreateAsync(body) : await recipes.SaveAsync(id, body);
            if (result.Outcome == ApiOutcome.Ok)
            {
                id = Landed(id, body, resent, result.Value!, epoch);
                last = result;
                continue;
            }

            if (result.Outcome is ApiOutcome.Failed or ApiOutcome.Unavailable or ApiOutcome.TooMany)
            {
                _failedAt = _time.GetUtcNow();
            }

            if (result.Outcome == ApiOutcome.TooMany && id < 0)
            {
                _newPausedUntil = _time.GetUtcNow() + (result.RetryAfter ?? RetryDelay);
            }

            // Gone from the device while the call ran: deleted, or the session ended.
            if (store.Find(id) is not { } current)
                return result;

            var problem = result.Outcome switch
            {
                ApiOutcome.Invalid => DeviceProblem.Refused,
                ApiOutcome.TooLarge => DeviceProblem.TooLarge,
                ApiOutcome.Conflict => DeviceProblem.Changed,
                ApiOutcome.NotFound or ApiOutcome.Forbidden => DeviceProblem.Gone,
                _ => DeviceProblem.None,
            };
            if (problem == DeviceProblem.None)
            {
                if (result.Outcome == ApiOutcome.SignedOut)
                {
                    await account.SessionEndedAsync();
                }

                return result;
            }

            current.Unanswered = null;
            // The member saved again during the call, or before this send of an older body: that save gets its own answer. So does
            // a save that another tab put on a newer version meanwhile.
            if (!IsSameSave(current.Queued, body) || current.Version != body.Version)
            {
                store.Put(current);
                continue;
            }

            current.Problem = problem;
            current.Errors = [.. result.Errors];
            store.Put(current);
            return result;
        }

        return last;
    }

    // Returns the id the recipe has from now on.
    private int Landed(int id, RecipeSave body, bool resent, RecipeDetails landed, int epoch)
    {
        // A create sent again answers with the recipe as it is now, which may have been changed elsewhere since. What is
        // saved next then goes on the first version, so that change is not written over: the server refuses the save.
        var version = resent && id < 0 ? 1 : landed.Version;
        int? importJobId = null;
        if (store.Find(id) is { } recipe)
        {
            recipe.Unanswered = null;
            if (recipe.Queued is not null && IsSameSave(recipe.Queued, body))
            {
                recipe.Queued = null;
            }

            recipe.Version = version;
            recipe.IsPublished = !landed.IsDraft;
            recipe.Problem = DeviceProblem.None;
            recipe.Errors = [];
            importJobId = recipe.ImportJobId;
            recipe.ImportJobId = null;
            store.Put(recipe);
        }
        else if (id < 0 && store.SentAs(id) is null)
        {
            // Dropped from the device during the call: nothing follows it. When another tab sent it first, an open page does.
            return landed.Id;
        }

        if (id < 0)
        {
            photos.Move(id, landed.Id);
            store.MarkSent(id, landed.Id);
            shopping.Rename(id, landed.Id);
            guestRules.Rename(id, landed.Id);
            // The place goes with the version the cooking page reads, which is the server's.
            cooking.Rename(id, landed.Id, landed.Version);
            _ = timers.RenameAsync(id, landed.Id);
        }

        if (store.Find(landed.Id) is { IsEmpty: true })
        {
            store.Remove(landed.Id);
        }

        editor.Landed(id, landed, version);
        // The first save of a recipe from an import ends its job, so its card leaves Home. A failed call leaves the card, which has Remove.
        if (importJobId is { } jobId)
        {
            _ = importJobs.RemoveAsync(jobId);
        }

        _ = copies.RefreshAsync(landed, epoch);
        if (id < 0)
        {
            Created?.Invoke(id, landed.Id);
        }

        return landed.Id;
    }

    private void OnStatusChanged()
    {
        var was = _wasUnreachable;
        _wasUnreachable = status.IsUnreachable;
        if (was && !status.IsUnreachable)
        {
            _reloadDue = true;
            _ = ResumeAsync();
        }
    }

    // After the start and after a reconnect: send, then the list and the copies follow what the server has now.
    private async Task ResumeAsync()
    {
        try
        {
            // The start's own work goes first.
            await Task.Yield();
            if (account.Me is null && !account.IsOff)
                return;

            // A send that just failed waits for the retry: a call that fails while the health check answers would else repeat without a pause.
            var justFailed = _failedAt is { } failed && _time.GetUtcNow() - failed < RetryDelay;
            var landed = !justFailed && await SendAllAsync();
            if (landed || _reloadDue)
            {
                _reloadDue = false;
                await ReloadAsync();
            }

            if (!justFailed)
            {
                // Not awaited: an upload has no time limit. It reports its own errors.
                _ = SendPhotosAsync();
            }

            // Fetched before anything needs them, so the editor and the text import have them without a connection.
            if (kept.IsOld && !status.IsUnreachable)
            {
                await imports.GramsPerCupAsync();
                await recipes.IngredientsAsync();
            }
        }
        catch (Exception exception)
        {
            // Runs in the background, so nobody awaits it: an unexpected error is reported instead of lost.
            ClientErrorLogger.ReportHandled($"Sending the kept work failed unexpectedly: {exception.Message}", exception.ToString());
        }
    }

    private async Task ReloadAsync()
    {
        var result = await recipes.ListAsync(RecipeQuery.Home);
        if (!result.IsOk)
            return;

        list.Update(result.Value!.Recipes);
        Reloaded?.Invoke();
        await copies.SyncAsync();
    }

    private async Task RetryAsync()
    {
        if (_retrying)
            return;

        _retrying = true;
        try
        {
            while (store.All.Any(recipe => recipe.IsWaiting) || photos.All.Any(photo => !photo.Refused))
            {
                await Task.Delay(RetryDelay, _time, _disposed.Token);
                // Without a connection the reconnect sends.
                if (status.IsUnreachable)
                    continue;

                if (await SendAllAsync())
                {
                    await ReloadAsync();
                }

                // Not awaited: saves that fail during a slow upload still get their retry.
                _ = SendPhotosAsync();
            }
        }
        catch (OperationCanceledException)
        {
            // The app closes.
        }
        catch (Exception exception)
        {
            ClientErrorLogger.ReportHandled($"Sending the kept work again failed unexpectedly: {exception.Message}", exception.ToString());
        }
        finally
        {
            _retrying = false;
        }
    }

    private static ApiResult<RecipeDetails> Answer(ApiOutcome outcome) => new(outcome, null, []);

    // Whether two saves hold the same recipe, apart from what only the sending sets.
    private static bool IsSameSave(RecipeSave? one, RecipeSave other) =>
        one is not null && Json(one) == Json(other);

    private static string Json(RecipeSave save) =>
        JsonSerializer.Serialize(save with { Version = 0, CreateKey = null }, RSipeJsonContext.Default.RecipeSave);
}

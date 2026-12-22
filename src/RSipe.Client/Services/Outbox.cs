using System.Text.Json;
using RSipe.Lib;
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
    StepTimerService timers,
    TimeProvider? time = null) : IDisposable
{
    public static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(30);

    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private readonly CancellationTokenSource _disposed = new();
    private bool _started;
    private bool _wasUnreachable;
    private bool _isConfirmed;
    private bool _retrying;
    private bool _reloadDue;
    private DateTimeOffset? _failedAt;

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

            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Sends everything that waits, oldest first, once the server said who is signed in (or login is off): the session may be
    /// another member's than the one on the device. Returns true when something landed.
    /// </summary>
    public async Task<bool> SendAllAsync()
    {
        if (account.Me is null && !account.IsOff)
            return false;

        var landed = false;
        foreach (var id in store.All.Where(recipe => recipe.IsWaiting).OrderBy(recipe => recipe.QueuedAt).Select(recipe => recipe.Id).ToList())
        {
            var result = await SendAsync(id);
            landed |= result.IsOk;
            if (result.Outcome is ApiOutcome.SignedOut or ApiOutcome.Unavailable or ApiOutcome.TooMany)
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

            var resent = recipe.Unanswered is not null;
            var body = recipe.Unanswered ?? recipe.Queued! with { Version = recipe.Version, CreateKey = id < 0 ? recipe.CreateKey : null };
            // Kept before the call: an app that closes during it then knows the call may have landed.
            recipe.Unanswered = body;
            store.Put(recipe);
            var result = id < 0 ? await recipes.CreateAsync(body) : await recipes.SaveAsync(id, body);
            if (result.Outcome == ApiOutcome.Ok)
            {
                id = Landed(id, body, resent, result.Value!);
                last = result;
                continue;
            }

            if (result.Outcome is ApiOutcome.Failed or ApiOutcome.Unavailable or ApiOutcome.TooMany)
            {
                _failedAt = _time.GetUtcNow();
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
            // The member saved again during the call, or before this send of an older body: that save gets its own answer.
            if (!IsSameSave(current.Queued, body))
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
    private int Landed(int id, RecipeSave body, bool resent, RecipeDetails landed)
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
            store.MarkSent(id, landed.Id);
            shopping.Rename(id, landed.Id);
            // The place goes with the version the cooking page reads, which is the server's.
            cooking.Rename(id, landed.Id, landed.Version);
            _ = timers.RenameAsync(id, landed.Id);
        }

        if (store.Find(landed.Id) is { IsEmpty: true })
        {
            store.Remove(landed.Id);
        }

        editor.Landed(id, landed, version);
        // The first save of a recipe from a photo import ends its job, so its card leaves Home. A failed call leaves the card, which has Remove.
        if (importJobId is { } jobId)
        {
            _ = importJobs.RemoveAsync(jobId);
        }

        _ = copies.RefreshAsync(landed.Id);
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

        list.Update(result.Value!);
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
            while (store.All.Any(recipe => recipe.IsWaiting))
            {
                await Task.Delay(RetryDelay, _time, _disposed.Token);
                // Without a connection the reconnect sends.
                if (!status.IsUnreachable && await SendAllAsync())
                {
                    await ReloadAsync();
                }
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

using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using RSipe.Client.Components;
using RSipe.Client.Resources;
using RSipe.Client.Scanning;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Pages.Editor;

/// <summary>
/// What the editor's three pages share: loading the recipe into <see cref="RecipeEditor"/> when it
/// does not hold it yet, saving, and the errors and messages that come back.
/// </summary>
public abstract class EditorPage : ComponentBase, IDisposable
{
    [Inject]
    protected RecipeEditor Editor { get; set; } = default!;

    [Inject]
    protected RecipeApi Recipes { get; set; } = default!;

    [Inject]
    protected RecipeCopies Copies { get; set; } = default!;

    [Inject]
    protected ProductApi Products { get; set; } = default!;

    [Inject]
    protected StartTimeStore StartTimes { get; set; } = default!;

    [Inject]
    protected IStringLocalizer<Strings> Text { get; set; } = default!;

    [Inject]
    protected NavigationManager Navigation { get; set; } = default!;

    [Inject]
    protected AccountStore Account { get; set; } = default!;

    [Inject]
    protected ApiStatus Api { get; set; } = default!;

    [Inject]
    protected DeviceRecipeStore Device { get; set; } = default!;

    [Inject]
    protected Outbox Outbox { get; set; } = default!;

    [Inject]
    protected PendingPhotoStore Photos { get; set; } = default!;

    [Inject]
    protected IPhotoFiles PhotoFiles { get; set; } = default!;

    [Inject]
    protected GuestRulesStore GuestStore { get; set; } = default!;

    /// <summary>How often typing is kept on the device.</summary>
    public static readonly TimeSpan KeepEvery = TimeSpan.FromMilliseconds(500);

    private readonly CancellationTokenSource _closed = new();

    // The id of a new recipe that this page kept on the device, while the address has none yet.
    private int? _newId;

    // Whether the recipe waits to be sent, and why it was not taken, as the page shows it.
    private (bool Waiting, DeviceProblem Problem) _keptStatus;

    /// <summary>The recipe's id; empty on page 1 of a new recipe.</summary>
    [Parameter]
    public int? Id { get; set; }

    /// <summary>
    /// How loading the recipe ended; empty while it loads or when nothing had to load. Also
    /// <c>SignedOut</c> after the session ends: the editor is closed then, and the page shows the
    /// sign-in form.
    /// </summary>
    protected ApiOutcome? LoadOutcome { get; private set; }

    /// <summary>The id the recipe has now: a new recipe made on this device gets its server id when it is sent.</summary>
    protected int? RecipeId => (Id ?? _newId) is { } id ? Device.SentAs(id) ?? id : null;

    // The id this draft has now, after another tab may have sent it under a server id.
    private int? CurrentId(RecipeDraft draft)
    {
        if (!Editor.HoldsDraft(draft))
            return null;

        Editor.FollowSent(Device.SentAs);
        return Editor.Id;
    }

    // A photo answer belongs to this draft and change, also when the recipe's id moved.
    private bool PhotoCurrent(RecipeDraft draft, PhotoSlot slot, int generation) =>
        Editor.HoldsDraft(draft) && slot.IsCurrent(generation);

    protected bool Ready
    {
        get
        {
            Editor.FollowSent(Device.SentAs);
            return Editor.Holds(RecipeId);
        }
    }

    /// <summary>What the device keeps of the recipe, or <see langword="null"/>.</summary>
    protected DeviceRecipe? Kept => Editor.Id is { } id ? Device.Find(id) : null;

    protected IReadOnlyList<RuleError> Errors { get; set; } = [];

    /// <summary>The text of a message about the last save, such as "Couldn't save".</summary>
    protected string? Message { get; set; }

    /// <summary>True after a save was refused because the recipe changed on another device.</summary>
    protected bool IsStale { get; set; }

    protected bool Busy { get; private set; }

    /// <summary>
    /// True while a picked photo is being made ready and its field can show (the box field only for a product):
    /// the save buttons and the notices' sends stay off.
    /// </summary>
    protected bool PhotoBusy => Editor.Dish.Preparing || (Editor.Box.Preparing && Editor.Draft?.Source == SourceKind.Product);

    /// <summary>True while the page sends a photo of the saved recipe itself (ApplyPhotosAsync).</summary>
    protected bool SendingPhoto { get; private set; }

    /// <summary>True after the member left the page.</summary>
    protected bool Closed => _closed.IsCancellationRequested;

    /// <summary>The page's back button, set by each page's markup.</summary>
    protected BackLink? BackButton { get; set; }

    /// <summary>The text of a message about a photo that was not sent after the recipe saved.</summary>
    protected string? PhotoMessage { get; private set; }

    /// <summary>True when "Try again" can help: a photo change still waits.</summary>
    protected bool PhotoCanRetry => PhotoMessage is not null && (Editor.Dish.HasPending || Editor.Box.HasPending);

    protected RecipeDraft Draft => Editor.Draft!;

    /// <summary>Returns true for the fields this page shows, such as <c>name</c> on page 1.</summary>
    protected abstract bool ShowsField(string field);

    protected override void OnInitialized()
    {
        Account.Changed += OnAccountChanged;
        Api.Changed += OnConnectionChanged;
        Device.Changed += OnKeptChanged;
        Photos.Changed += OnPhotosChanged;
        Editor.Dish.Changed += OnPhotoSlotChanged;
        Editor.Box.Changed += OnPhotoSlotChanged;
    }

    public virtual void Dispose()
    {
        Account.Changed -= OnAccountChanged;
        Api.Changed -= OnConnectionChanged;
        Device.Changed -= OnKeptChanged;
        Photos.Changed -= OnPhotosChanged;
        Editor.Dish.Changed -= OnPhotoSlotChanged;
        Editor.Box.Changed -= OnPhotoSlotChanged;
        // What was typed since the last tick: the next page of the editor, or a later visit, starts with it.
        Outbox.KeepTyping();
        // The phone's Back runs no Cancel: going back to the original drops a copy nobody changed, so no new recipe is left behind.
        if (Editor.IsDroppedOnLeaveTo(Navigation.ToBaseRelativePath(Navigation.Uri)))
        {
            Cancel();
        }
        _closed.Cancel();
    }

    // Autosave writes on each tick, so the page only renders when what it shows changes.
    private void OnKeptChanged()
    {
        var kept = Kept;
        var status = (kept?.IsWaiting == true, kept?.Problem ?? DeviceProblem.None);
        if (status == _keptStatus)
            return;

        _keptStatus = status;
        _ = InvokeAsync(StateHasChanged);
    }

    private void OnPhotosChanged() => _ = InvokeAsync(ShowWaitingPhotoAsync);

    // A photo field started or ended a wait: the save buttons and the notices follow.
    private void OnPhotoSlotChanged() => _ = InvokeAsync(StateHasChanged);

    // Shows the dish photo that is kept on the device for the recipe, when there is one.
    private async Task ShowWaitingPhotoAsync()
    {
        var shown = Editor.Dish.Waiting;
        var id = Editor.Id;
        var draft = Editor.Draft;
        var photo = id is { } recipeId ? Photos.Find(recipeId, Account.MemberId) : null;
        var open = photo is null ? null : await Photos.PreviewAsync(photo);
        // Another recipe, or another visit to the same recipe, opened during the read: this photo is not its photo.
        if (draft is null || !Editor.Holds(id, draft))
            return;

        Editor.Dish.Waiting = open is { } preview ? (preview.PreviewUrl, photo!.Width, photo.Height, photo.Refused) : null;

        if (shown != Editor.Dish.Waiting)
        {
            StateHasChanged();
        }
    }

    /// <summary>Drops the kept dish photo that waits for this recipe.</summary>
    protected async Task RemoveWaitingPhotoAsync()
    {
        Editor.Dish.Waiting = null;
        if (Editor.Id is { } id)
        {
            await Outbox.RemoveWaitingPhotoAsync(id);
        }
    }

    // Keeps the picked dish photo on the device, to be sent later. False when there is none, or the browser refuses.
    private async Task<bool> KeepDishPhotoAsync(RecipeDraft draft)
    {
        var slot = Editor.Dish;
        var generation = slot.Generation;
        // A recipe the device could not keep takes no photo: its negative id would be used again.
        if (!Device.IsKept || CurrentId(draft) is not { } id || slot.PickedHandle is not { } handle
            || !await Photos.KeepAsync(id, Account.MemberId, handle, slot.PickedWidth, slot.PickedHeight))
        {
            return false;
        }

        // The member opened another recipe or picked again: the keep stands, but it drops nothing here.
        if (!PhotoCurrent(draft, slot, generation))
            return false;

        slot.Drop();
        await ShowWaitingPhotoAsync();
        return true;
    }

    private async Task KeepTypingAsync()
    {
        using var timer = new PeriodicTimer(KeepEvery);
        try
        {
            while (await timer.WaitForNextTickAsync(_closed.Token))
            {
                Outbox.KeepTyping();
            }
        }
        catch (OperationCanceledException)
        {
            // The page closed.
        }
    }

    private void OnConnectionChanged() => _ = InvokeAsync(StateHasChanged);

    // The session can end under an open page: the editor closes then, and the page asks to sign in,
    // also after a load that went well.
    private void OnAccountChanged()
    {
        if (Account.State == AccountState.SignedOut)
        {
            LoadOutcome = ApiOutcome.SignedOut;
        }
        _ = InvokeAsync(StateHasChanged);
    }

    protected override void OnParametersSet()
    {
        if (Id is not null)
        {
            _newId = null;
        }
        else if (!Editor.Holds(RecipeId))
        {
            // A new recipe that was being typed when the app closed goes on where it was.
            if (Device.Find(DeviceRecipe.Typing) is { } typed)
            {
                Editor.Restore(typed);
            }
            else
            {
                Editor.StartNew();
            }
        }
    }

    // Set after a refused save or publish.
    private bool _focusInvalid;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // Once after a refused save: the focus goes to the first wrong field.
        if (_focusInvalid)
        {
            _focusInvalid = false;
            PageFocus.FirstInvalid();
        }

        if (!firstRender)
            return;

        // The app can start on this page: then this is Blazor's first render.
        StartTimes.RecordOnce();
        _ = KeepTypingAsync();
        if (!Ready && Id is not null)
        {
            await Task.Yield();
            await LoadAsync();
            return;
        }

        await ShowWaitingPhotoAsync();
    }

    /// <summary>Loads the recipe. What the device keeps of it wins over what the server has.</summary>
    protected Task LoadAsync() => LoadAsync(newest: false);

    /// <summary>Loads the recipe as the server has it, dropping what the device keeps of it.</summary>
    protected Task LoadNewestAsync() => LoadAsync(newest: true);

    private async Task LoadAsync(bool newest)
    {
        LoadOutcome = null;
        IsStale = false;
        Errors = [];
        Message = null;
        StateHasChanged();

        var id = RecipeId!.Value;
        // A negative id is a recipe that is only on this device.
        if (id < 0)
        {
            if (Device.Find(id) is { } own)
            {
                Editor.Restore(own);
                LoadOutcome = ApiOutcome.Ok;
            }
            else
            {
                LoadOutcome = ApiOutcome.NotFound;
            }
            StateHasChanged();
            await ShowWaitingPhotoAsync();
            return;
        }

        // Without a connection the device's copy opens in the editor. "Load the newest" never takes one.
        var result = newest ? await Recipes.GetAsync(id) : await Copies.GetAsync(id);
        LoadOutcome = result.Outcome;
        // Only an answer of the server drops the device's version: a load that fails keeps it.
        if (newest && result is { IsOk: true, FromCopy: false })
        {
            Device.Remove(id);
        }

        // Only the author edits a recipe, and the admin a published one of another member.
        if (result.Value is { IsMine: false } && !Account.IsAdmin)
        {
            LoadOutcome = ApiOutcome.Forbidden;
        }
        else if (Device.Find(id) is { } kept)
        {
            Editor.Restore(kept, result.Value);
            LoadOutcome = ApiOutcome.Ok;
        }
        else if (result.Value is { } recipe)
        {
            Editor.Load(recipe);
        }
        StateHasChanged();
        await ShowWaitingPhotoAsync();
    }

    /// <summary>Closes what the page has open of the recipe's parts, before another version of it takes their place.</summary>
    protected virtual void CloseOpenForms()
    {
    }

    /// <summary>After "Keep mine" or "Keep the other" on a recipe that changed on another device.</summary>
    protected async Task PickedAsync(bool keptMine)
    {
        if (!keptMine)
        {
            CloseOpenForms();
            await LoadAsync();
        }
        else
        {
            IsStale = false;
            Errors = Kept?.Errors ?? [];
            // A photo picked before the refused save still waits in the editor.
            if (Kept is null && (Editor.Dish.HasPending || Editor.Box.HasPending))
            {
                await RetryPhotosAsync();
            }

            StateHasChanged();
        }

        // The choice's buttons go with it, and the focus with them: it goes to the back button.
        if (!Closed && Kept?.Problem != DeviceProblem.Changed && BackButton is { } back)
        {
            await back.FocusAsync();
        }
    }

    /// <summary>True for a field of the variations that page 3 shows: <c>variations[0].steps[1].text</c>, <c>variations[0].steps.ingredients</c>.</summary>
    protected static bool IsVariationStepField(string field) => field.StartsWith("variations[", StringComparison.Ordinal) && field.Contains("].steps", StringComparison.Ordinal);

    /// <summary>True for a field of the variations that page 2 shows: the list, a name, a change.</summary>
    protected static bool IsVariationIngredientField(string field) =>
        field == "variations" || (field.StartsWith("variations[", StringComparison.Ordinal) && !IsVariationStepField(field));

    /// <summary>The text of the first error on <paramref name="field"/>, or <see langword="null"/>.</summary>
    protected string? ErrorFor(string field) =>
        Errors.FirstOrDefault(error => error.Field == field) is { } error ? RecipeText.Rule(Text, error) : null;

    /// <summary>The errors this page doesn't show next to a field, each with the page that has the field.</summary>
    protected IEnumerable<(string Page, string Href, string Text)> OtherErrors() =>
        Errors.Where(error => !ShowsField(error.Field)).Select(error =>
        {
            var (page, path) = error.Field switch
            {
                var field when field.StartsWith("ingredients", StringComparison.Ordinal) || IsVariationIngredientField(field) => (Text["PageIngredients"].Value, "/ingredients"),
                var field when field.StartsWith("steps", StringComparison.Ordinal) || IsVariationStepField(field) || field is "readyInMinutes" or "stepLayout" => (Text["PageSteps"].Value, "/steps"),
                _ => (Text["PageBasics"].Value, ""),
            };
            return (page, $"recipes/{Editor.Id}/edit{path}", RecipeText.Rule(Text, error));
        });

    /// <summary>
    /// Checks the recipe and saves it: a new recipe becomes a draft, a draft or a published recipe
    /// is saved over. The save is kept on the device first, then sent. Returns true when the page can go on: the server took it,
    /// or, with no answer or too many new recipes today, the device kept it and nothing else needs the server. A box photo, a
    /// photo removal and publishing do. <paramref name="toPublish"/> (the Publish button) also checks the publish rules, as
    /// every save of a published recipe does.
    /// </summary>
    protected async Task<bool> SaveAsync(bool toPublish)
    {
        Message = null;
        PhotoMessage = null;
        IsStale = false;

        // Another tab may have sent this new recipe since the page last drew.
        Editor.FollowSent(Device.SentAs);
        var (save, unreadable) = Editor.ToSave();
        var publishing = toPublish || Editor.IsPublished;
        var rules = publishing ? RecipeRules.CheckPublish(save) : RecipeRules.CheckSave(save);
        if (publishing)
        {
            rules = [
                .. rules,
                .. RecipeRules.CheckCoverage(Draft.CoverageEntries(RecipeText.Language).Select(entry => entry.Ingredient), save.Steps),
                .. Draft.CheckVariationCoverage(RecipeText.Language),
            ];
        }
        // A number that could not be read also breaks its range rule: show only "type a number".
        Errors = [.. unreadable, .. rules.Where(rule => unreadable.All(error => error.Field != rule.Field))];
        var tooBig = TakeTooBig();
        if (Errors.Count > 0 || tooBig)
        {
            _focusInvalid = true;
            return false;
        }

        var draft = Draft;
        Busy = true;
        try
        {
            var kept = Outbox.Keep(Editor.Id, save, StoredForm.Of(draft), Editor.Version, Editor.IsPublished, Editor.TakeImportJob());
            Editor.KeptAs(kept);
            if (Id is null)
            {
                _newId = kept;
            }

            // The picked dish photo is kept before the save is sent: a session that ends or a refused save then loses
            // neither. Outbox sends it once the recipe is on the server.
            var photoGeneration = Editor.Dish.Generation;
            var photoKept = await KeepDishPhotoAsync(draft);
            // Another visit or a newer pick owns the editor now: this save leaves its state alone.
            if (!PhotoCurrent(draft, Editor.Dish, photoGeneration))
                return false;

            // Not kept: the editor sends the pick or the removal itself, and an older kept photo must not land after it.
            if (!photoKept && Editor.Dish.HasPending)
            {
                await RemoveWaitingPhotoAsync();
            }

            var result = await Outbox.SendAsync(CurrentId(draft) ?? kept);
            // The editor closed, holds another recipe, or reopened this one: the save stands, and there is nothing more to do here.
            if (!PhotoCurrent(draft, Editor.Dish, photoGeneration))
                return false;

            switch (result.Outcome)
            {
                case ApiOutcome.Ok:
                    // The recipe is saved either way; a photo that failed keeps the page, with "Try again".
                    var photosChange = Editor.Dish.HasPending || Editor.Box.HasPending || draft.BoxPhotoFromProduct;
                    PhotoMessage = null;
                    Editor.DropBoxUnlessProduct();
                    var dishGeneration = Editor.Dish.Generation;
                    var boxGeneration = Editor.Box.Generation;
                    var photosDone = await ApplyPhotosAsync();
                    if (!Editor.HoldsDraft(draft) || !Editor.Dish.IsCurrent(dishGeneration) || !Editor.Box.IsCurrent(boxGeneration))
                        return false;

                    // Outbox refreshes the copy on the device after the save; a photo change here needs one more. A photo
                    // call that answers 401 ends the session and closes the editor: no recipe to refresh then.
                    if (photosChange && CurrentId(draft) is { } savedId)
                    {
                        _ = Copies.RefreshAsync(savedId);
                    }

                    return photosDone && Editor.HoldsDraft(draft);
                case ApiOutcome.Invalid:
                    Errors = result.Errors;
                    TakeTooBig();
                    _focusInvalid = true;
                    break;
                case ApiOutcome.TooLarge:
                    Message = RecipeText.TooBig(Text);
                    break;
                case ApiOutcome.Conflict:
                    IsStale = true;
                    break;
                case ApiOutcome.SignedOut:
                    await EndSessionAsync();
                    break;
                case ApiOutcome.Forbidden or ApiOutcome.NotFound:
                    Message = Text["NotYours"];
                    break;
                default:
                    return WaitsOnDevice(toPublish, result);
            }

            return false;
        }
        finally
        {
            Busy = false;
        }
    }

    // No answer, or too many new recipes today: the save waits on the device and goes by itself. Returns true when the page
    // can go on as after a save.
    private bool WaitsOnDevice(bool toPublish, ApiResult<RecipeDetails> result)
    {
        // The dish photo is kept already. A box photo, or a removal, needs the server.
        var photoWaits = Editor.Dish.HasPending || Editor.Box.HasPending;
        Message = !Device.IsKept ? Text["NotKept"].Value
            : result.Outcome == ApiOutcome.TooMany && (photoWaits || toPublish)
                ? $"{Text["TooManyRecipes"]} {Text[photoWaits ? "TooManyNoPhoto" : "TooManyNotPublished"]} {AccountText.TryAgain(Text, result.RetryAfter)}"
            : photoWaits ? Text["PhotoNeedsConnection"].Value
            : toPublish ? Text["PublishNeedsConnection"].Value
            : null;
        return Message is null;
    }

    // The size rule is about the whole recipe, not a field: it leaves Errors and shows as the message at the top of the
    // page. Returns true when it was there.
    private bool TakeTooBig()
    {
        Errors = RecipeText.WithoutTooBig(Errors, out var tooBig);
        if (tooBig)
        {
            Message = RecipeText.TooBig(Text);
        }

        return tooBig;
    }

    /// <summary>Sends the photo changes that wait again, after one failed.</summary>
    protected async Task RetryPhotosAsync()
    {
        // A second tap while the first send runs would send the photo twice, and no send starts while a pick is made ready.
        if (Busy || PhotoBusy)
            return;

        Busy = true;
        try
        {
            if (Editor.Draft is not { } draft)
                return;

            PhotoMessage = null;
            Editor.DropBoxUnlessProduct();
            var dishGeneration = Editor.Dish.Generation;
            var boxGeneration = Editor.Box.Generation;
            await ApplyPhotosAsync();
            // A photo call that answers 401 ends the session and closes the editor: no recipe to refresh then.
            if (Editor.HoldsDraft(draft) && Editor.Dish.IsCurrent(dishGeneration) && Editor.Box.IsCurrent(boxGeneration)
                && CurrentId(draft) is { } recipeId)
            {
                _ = Copies.RefreshAsync(recipeId);
            }
        }
        finally
        {
            Busy = false;
        }
    }

    // Sends the photo changes of the saved recipe: the dish's, then the box's, then the box photo from the product.
    // Returns true when none waits any more and none failed. A recipe that is not a product has no box photo: a picked one is dropped.
    private async Task<bool> ApplyPhotosAsync()
    {
        if (Editor.Draft is not { } draft)
            return false;

        // The sign while the page sends a picked photo itself. A removal sends no photo and gets no sign, and a
        // dish photo the device keeps goes in the background and gets none either.
        SendingPhoto = Editor.Dish.PickedHandle is not null || Editor.Box.PickedHandle is not null;
        if (SendingPhoto)
        {
            StateHasChanged();
        }

        try
        {
            foreach (var slot in new[] { Editor.Dish, Editor.Box })
            {
                if (!slot.HasPending)
                    continue;

                var generation = slot.Generation;
                var message = await SendPhotoAsync(slot, draft, generation);
                // The answer belongs to this visit and change only. A newer recipe or pick owns the slot now.
                if (!PhotoCurrent(draft, slot, generation))
                    return false;

                if (message is not null)
                {
                    PhotoMessage = message;
                    return false;
                }
            }
        }
        finally
        {
            SendingPhoto = false;
            StateHasChanged();
        }

        if (!Editor.HoldsDraft(draft))
            return false;

        return await TakeBoxPhotoFromProductAsync(draft);
    }

    // After a scan, the saved recipe asks the server for the box photo from Open Food Facts, once, and only when the recipe is still a
    // product recipe with no box photo and the author picked none. A box without a photo leaves the recipe as it is. Returns false
    // after another failure, which shows the photo message, as a failed upload does.
    private async Task<bool> TakeBoxPhotoFromProductAsync(RecipeDraft draft)
    {
        if (!Editor.HoldsDraft(draft))
            return false;

        if (!draft.BoxPhotoFromProduct)
            return true;

        draft.BoxPhotoFromProduct = false;
        // The page's own change, not typing: nothing of it is kept on the device.
        Editor.Mark();
        if (draft.Source != SourceKind.Product || draft.SourceBarcode.Length == 0 || Editor.Box.HasPhoto)
            return true;

        var generation = Editor.Box.Generation;
        if (CurrentId(draft) is not { } id)
            return false;

        var taken = await Products.BoxPhotoAsync(id);
        // The answer stands server-side, but another visit or a newer box pick owns the editor now.
        if (!PhotoCurrent(draft, Editor.Box, generation))
            return false;

        switch (taken.Outcome)
        {
            case ApiOutcome.Ok:
                Editor.Box.Done(taken.Value);
                return true;
            case ApiOutcome.NotFound:
                return true;
            case ApiOutcome.SignedOut:
                await EndSessionAsync();
                return false;
            case ApiOutcome.TooMany:
                PhotoMessage = Text["PhotoTooMany"];
                return false;
            default:
                // Not PhotoNotSent: the server is not asked again, so "Save again to send it" would be false.
                PhotoMessage = Text["ProductPhotoNotLoaded"];
                return false;
        }
    }

    // Returns null when the change is done, else the message to show.
    private async Task<string?> SendPhotoAsync(PhotoSlot slot, RecipeDraft draft, int generation)
    {
        if (CurrentId(draft) is not { } id)
            return null;

        if (slot.PickedHandle is { } handle)
        {
            var sent = await Outbox.AfterPhotoSendsAsync(() => Recipes.PutPhotoAsync(id, slot.Kind, handle, PhotoFiles.UploadAsync));
            // The change stands server-side, but another visit or a newer pick owns the slot now.
            if (!PhotoCurrent(draft, slot, generation))
                return null;

            if (sent.IsOk)
            {
                slot.Done(sent.Value);
            }
            return sent.IsOk ? null : await PhotoMessageForAsync(sent.Outcome, slot, draft, generation);
        }

        var deleted = await Outbox.AfterPhotoSendsAsync(() => Recipes.DeletePhotoAsync(id, slot.Kind));
        if (!PhotoCurrent(draft, slot, generation))
            return null;

        if (deleted.IsOk)
        {
            slot.Done(null);
        }
        return deleted.IsOk ? null : await PhotoMessageForAsync(deleted.Outcome, slot, draft, generation);
    }

    private async Task<string> PhotoMessageForAsync(ApiOutcome outcome, PhotoSlot slot, RecipeDraft draft, int generation)
    {
        // A failure must not change another visit's slot or a newer pick either.
        if (PhotoCurrent(draft, slot, generation))
        {
            slot.Failed(outcome);
        }
        switch (outcome)
        {
            case ApiOutcome.Invalid:
                return Text["PhotoRefused"];
            case ApiOutcome.TooMany:
                return Text["PhotoTooMany"];
            case ApiOutcome.SignedOut:
                await EndSessionAsync();
                return Text["SessionEnded"];
            case ApiOutcome.Forbidden or ApiOutcome.NotFound:
                return Text["NotYours"];
            default:
                return Text["PhotoNotSent"];
        }
    }

    /// <summary>Publishes the saved recipe. Returns true when it is published and the editor still holds the recipe.</summary>
    protected async Task<bool> PublishAsync()
    {
        Busy = true;
        try
        {
            var epoch = Copies.Epoch;
            var id = Editor.Id!.Value;
            var result = await Recipes.PublishAsync(id);
            switch (result.Outcome)
            {
                case ApiOutcome.Ok:
                    _ = Copies.RefreshAsync(result.Value!, epoch);
                    // The editor may hold another recipe now: the publish stands, but its id and version must not land on that draft.
                    if (!Editor.Holds(id))
                        return false;
                    Editor.Saved(result.Value!);
                    return true;
                case ApiOutcome.Invalid:
                    Errors = result.Errors;
                    _focusInvalid = true;
                    break;
                case ApiOutcome.Conflict:
                    IsStale = true;
                    break;
                case ApiOutcome.SignedOut:
                    await EndSessionAsync();
                    break;
                case ApiOutcome.Forbidden or ApiOutcome.NotFound:
                    Message = Text["NotYours"];
                    break;
                default:
                    Message = Text["SaveFailed"];
                    break;
            }

            return false;
        }
        finally
        {
            Busy = false;
        }
    }

    // For a 401: a member's session ended, so the editor closes and the page shows the sign-in
    // form. With no member signed in, the page shows a message instead.
    protected async Task EndSessionAsync()
    {
        if (!await Account.SessionEndedAsync())
        {
            Message = Account.IsOff ? Text["SignInComing"] : Text["SessionEnded"];
        }
    }

    /// <summary>Goes to another page of the editor.</summary>
    protected void GoTo(string path) => Navigation.NavigateTo($"recipes/{Editor.Id}{path}");

    /// <summary>Drops what was typed: the editor closes. A save that waits to be sent stays.</summary>
    protected void Cancel()
    {
        if (Ready)
        {
            Outbox.Discard(Editor.Id);
        }

        Editor.Close();
    }

    protected string CancelHref => Id is null ? Editor.NewBackHref : GuestRulesStore.With($"recipes/{Id}", GuestStore.MarkerOf(Id.Value));
}

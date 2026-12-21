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
    protected ImportJobApi ImportJobs { get; set; } = default!;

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

    /// <summary>The recipe's id; empty on page 1 of a new recipe.</summary>
    [Parameter]
    public int? Id { get; set; }

    /// <summary>
    /// How loading the recipe ended; empty while it loads or when nothing had to load. Also
    /// <c>SignedOut</c> after the session ends: the editor is closed then, and the page shows the
    /// sign-in form.
    /// </summary>
    protected ApiOutcome? LoadOutcome { get; private set; }

    protected bool Ready => Editor.Holds(Id);

    protected IReadOnlyList<RuleError> Errors { get; set; } = [];

    /// <summary>The text of a message about the last save, such as "Couldn't save".</summary>
    protected string? Message { get; set; }

    /// <summary>True after a save was refused because the recipe changed on another device.</summary>
    protected bool IsStale { get; set; }

    protected bool Busy { get; private set; }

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
    }

    public virtual void Dispose()
    {
        Account.Changed -= OnAccountChanged;
        Api.Changed -= OnConnectionChanged;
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
        if (Id is null && !Editor.Holds(null))
        {
            Editor.StartNew();
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (!firstRender)
            return;

        // The app can start on this page: then this is Blazor's first render.
        StartTimes.RecordOnce();
        if (!Ready && Id is not null)
        {
            await Task.Yield();
            await LoadAsync();
        }
    }

    /// <summary>Loads the recipe from the API, dropping anything typed before.</summary>
    protected async Task LoadAsync()
    {
        LoadOutcome = null;
        IsStale = false;
        Errors = [];
        Message = null;
        StateHasChanged();

        var result = await Recipes.GetAsync(Id!.Value);
        LoadOutcome = result.Outcome;
        if (result.Value is { IsMine: false })
        {
            LoadOutcome = ApiOutcome.Forbidden;
        }
        else if (result.Value is { } recipe)
        {
            Editor.Load(recipe);
        }
        StateHasChanged();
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
    /// is saved over. Returns true when it saved. <paramref name="toPublish"/> also checks the
    /// publish rules, as every save of a published recipe does.
    /// </summary>
    protected async Task<bool> SaveAsync(bool toPublish)
    {
        Message = null;
        PhotoMessage = null;
        IsStale = false;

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
            return false;

        Busy = true;
        try
        {
            var result = Editor.Id is { } id ? await Recipes.SaveAsync(id, save) : await Recipes.CreateAsync(save);
            switch (result.Outcome)
            {
                case ApiOutcome.Ok:
                    Editor.Saved(result.Value!);
                    // The first save of a recipe from a photo import ends its job, so its card leaves Home. A failed call leaves the card, which has Remove.
                    if (Editor.TakeImportJob() is { } jobId)
                    {
                        _ = ImportJobs.RemoveAsync(jobId);
                    }

                    // The recipe is saved either way; a photo that failed keeps the page, with "Try again".
                    var photosDone = await ApplyPhotosAsync();
                    // The copy on the device follows the save and the photo change that came with it. A photo call that
                    // answers 401 ends the session and closes the editor: no recipe to refresh then.
                    if (Editor.Id is { } savedId)
                    {
                        _ = Copies.RefreshAsync(savedId);
                    }

                    return photosDone;
                case ApiOutcome.Invalid:
                    Errors = result.Errors;
                    TakeTooBig();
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
        // A second tap while the first send runs would send the photo twice.
        if (Busy)
            return;

        Busy = true;
        try
        {
            await ApplyPhotosAsync();
            // A photo call that answers 401 ends the session and closes the editor: no recipe to refresh then.
            if (Editor.Id is { } id)
            {
                _ = Copies.RefreshAsync(id);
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
        PhotoMessage = null;
        Editor.DropBoxUnlessProduct();

        foreach (var slot in new[] { Editor.Dish, Editor.Box })
        {
            if (!slot.HasPending)
                continue;

            var message = await SendPhotoAsync(slot);
            if (message is not null)
            {
                PhotoMessage = message;
                return false;
            }
        }

        return await TakeBoxPhotoFromProductAsync();
    }

    // After a scan, the saved recipe asks the server for the box photo from Open Food Facts, once, and only when the recipe is still a
    // product recipe with no box photo and the author picked none. A box without a photo leaves the recipe as it is. Returns false
    // after another failure, which shows the photo message, as a failed upload does.
    private async Task<bool> TakeBoxPhotoFromProductAsync()
    {
        var draft = Draft;
        if (!draft.BoxPhotoFromProduct)
            return true;

        draft.BoxPhotoFromProduct = false;
        if (draft.Source != SourceKind.Product || draft.SourceBarcode.Length == 0 || Editor.Box.HasPhoto || Editor.Id is not { } id)
            return true;

        var taken = await Products.BoxPhotoAsync(id);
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
                PhotoMessage = Text["PhotoNotSent"];
                return false;
        }
    }

    // Returns null when the change is done, else the message to show.
    private async Task<string?> SendPhotoAsync(PhotoSlot slot)
    {
        var id = Editor.Id!.Value;
        if (slot.PickedHandle is { } handle)
        {
            var sent = await Recipes.PutPhotoAsync(id, slot.Kind, handle);
            if (sent.IsOk)
            {
                slot.Done(sent.Value);
            }
            return sent.IsOk ? null : await PhotoMessageForAsync(sent.Outcome, slot);
        }

        var deleted = await Recipes.DeletePhotoAsync(id, slot.Kind);
        if (deleted.IsOk)
        {
            slot.Done(null);
        }
        return deleted.IsOk ? null : await PhotoMessageForAsync(deleted.Outcome, slot);
    }

    private async Task<string> PhotoMessageForAsync(ApiOutcome outcome, PhotoSlot slot)
    {
        slot.Failed(outcome);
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

    /// <summary>Publishes the saved recipe. Returns true when it is published.</summary>
    protected async Task<bool> PublishAsync()
    {
        Busy = true;
        try
        {
            var result = await Recipes.PublishAsync(Editor.Id!.Value);
            switch (result.Outcome)
            {
                case ApiOutcome.Ok:
                    Editor.Saved(result.Value!);
                    _ = Copies.RefreshAsync(result.Value!.Id);
                    return true;
                case ApiOutcome.Invalid:
                    Errors = result.Errors;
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

    /// <summary>Goes to another page of the editor, or to the recipe once it is done.</summary>
    protected void GoTo(string path) => Navigation.NavigateTo($"recipes/{Editor.Id}{path}");

    /// <summary>Drops what was typed: the editor closes.</summary>
    protected void Cancel() => Editor.Close();

    protected string CancelHref => Id is null ? "" : $"recipes/{Id}";
}

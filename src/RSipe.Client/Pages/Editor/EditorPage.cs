using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Localization;
using RSipe.Client.Components;
using RSipe.Client.Resources;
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
    protected StartTimeStore StartTimes { get; set; } = default!;

    [Inject]
    protected IStringLocalizer<Strings> Text { get; set; } = default!;

    [Inject]
    protected NavigationManager Navigation { get; set; } = default!;

    [Inject]
    protected AccountStore Account { get; set; } = default!;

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

    protected RecipeDraft Draft => Editor.Draft!;

    /// <summary>Returns true for the fields this page shows, such as <c>name</c> on page 1.</summary>
    protected abstract bool ShowsField(string field);

    protected override void OnInitialized() => Account.Changed += OnAccountChanged;

    public void Dispose() => Account.Changed -= OnAccountChanged;

    // The session can end under an open page: the editor closes then, and the page asks to sign in,
    // also after a load that went well.
    private void OnAccountChanged()
    {
        if (Account.State == AccountState.SignedOut)
            LoadOutcome = ApiOutcome.SignedOut;
        _ = InvokeAsync(StateHasChanged);
    }

    protected override void OnParametersSet()
    {
        if (Id is null && !Editor.Holds(null))
            Editor.StartNew();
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
            LoadOutcome = ApiOutcome.Forbidden;
        else if (result.Value is { } recipe)
            Editor.Load(recipe);
        StateHasChanged();
    }

    /// <summary>The text of the first error on <paramref name="field"/>, or <see langword="null"/>.</summary>
    protected string? ErrorFor(string field) =>
        Errors.FirstOrDefault(error => error.Field == field) is { } error ? RecipeText.Rule(Text, error) : null;

    /// <summary>The errors this page doesn't show next to a field, each with the page that has the field.</summary>
    protected IEnumerable<(string Page, string Href, string Text)> OtherErrors() =>
        Errors.Where(error => !ShowsField(error.Field)).Select(error =>
        {
            var (page, path) = error.Field switch
            {
                var field when field.StartsWith("ingredients", StringComparison.Ordinal) => (Text["PageIngredients"].Value, "/ingredients"),
                var field when field.StartsWith("steps", StringComparison.Ordinal) || field is "readyInMinutes" or "stepLayout" => (Text["PageSteps"].Value, "/steps"),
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
        IsStale = false;

        var (save, unreadable) = Editor.ToSave(RecipeText.Language);
        var rules = toPublish || Editor.IsPublished ? RecipeRules.CheckPublish(save) : RecipeRules.CheckSave(save);
        // A number that could not be read also breaks its range rule: show only "type a number".
        Errors = [.. unreadable, .. rules.Where(rule => unreadable.All(error => error.Field != rule.Field))];
        if (Errors.Count > 0)
            return false;

        Busy = true;
        try
        {
            var result = Editor.Id is { } id ? await Recipes.SaveAsync(id, save) : await Recipes.CreateAsync(save);
            switch (result.Outcome)
            {
                case ApiOutcome.Ok:
                    Editor.Saved(result.Value!);
                    return true;
                case ApiOutcome.Invalid:
                    Errors = result.Errors;
                    break;
                case ApiOutcome.Conflict:
                    IsStale = true;
                    break;
                case ApiOutcome.SignedOut:
                    if (!await SessionEndedAsync())
                        Message = Account.IsOff ? Text["SignInComing"] : Text["SessionEnded"];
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
                    return true;
                case ApiOutcome.Invalid:
                    Errors = result.Errors;
                    break;
                case ApiOutcome.SignedOut:
                    if (!await SessionEndedAsync())
                        Message = Text["SaveFailed"];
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

    /// <summary>
    /// For a 401. When a member was signed in, the session ended: the account forgets the device's
    /// data, so the editor closes and the page shows the sign-in form. Returns false when no member
    /// was signed in, and nothing changed.
    /// </summary>
    protected async Task<bool> SessionEndedAsync()
    {
        if (!Account.IsSignedIn)
            return false;

        await Account.SignedOutAsync();
        return true;
    }

    /// <summary>Goes to another page of the editor, or to the recipe once it is done.</summary>
    protected void GoTo(string path) => Navigation.NavigateTo($"recipes/{Editor.Id}{path}");

    /// <summary>Drops what was typed: the editor closes.</summary>
    protected void Cancel() => Editor.Close();

    protected string CancelHref => Id is null ? "" : $"recipes/{Id}";
}

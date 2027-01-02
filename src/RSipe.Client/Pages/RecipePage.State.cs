using Microsoft.AspNetCore.Components;
using RSipe.Client.Components;
using RSipe.Client.Services;
using RSipe.Lib.Cooking;
using RSipe.Lib.Food;
using RSipe.Lib.Offers;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Pages;

// The state of the recipe page, its address and its life: from the first render to the recipe on screen.
public partial class RecipePage
{
    private RecipeDetails? _recipe;

    // The recipe as the API sent it, with its translated copies; _recipe is the one shown.
    private RecipeDetails? _source;
    // The notes on the recipe shown. Apart from _source: newer notes must not replace that object, because the page knows that
    // the original is on screen by _source and _recipe being the same one (RecipeText.LangOf, RecipeEditor.StartCopy).
    private IReadOnlyList<PersonalNote>? _notes;
    // _source with those notes and ratings, for what builds a list entry from the recipe: the entry holds their stamp,
    // and the average and count of the ratings.
    private RecipeDetails? SourceWithNotesAndRatings => _source is null ? null : _source with { Notes = _notes, Ratings = _ratings };
    // The ratings on the recipe shown. Apart from _source, like the notes: a newer rating must not replace that object.
    private RecipeRatingsView? _ratings;

    // The contributed variation the page shows, when one is picked.
    private ContributedVariation? ShownContributed =>
        _variation < 0 ? _source?.ContributedVariations.FirstOrDefault(contributed => contributed.Number == _variation) : null;

    // The picked variation as a rating keeps it: a contributed one by its id, an author's one by its name; both null for the original.
    private int? RatingContributedVariationId => ShownContributed?.Id;

    private string? RatingAuthorVariationName => _variation >= 1 && _source is { } recipe && _variation <= recipe.Variations.Count ? recipe.Variations[_variation - 1].Name : null;
    private AppliedRecipe? _applied;
    private CookingSteps? _steps;
    private PrepAhead? _prepAhead;

    // True while the "Prep ahead" tab is open. Every recipe opens on "All steps".
    private bool _showPrep;
    private StepAmounts? _amounts;
    private int _variation;
    private int? _appliedFor;
    private string? _appliedMarker;

    // The checked rules (the member's and the guests') against the lines shown; empty until the rules have arrived.
    private FoodRuleReport _report = FoodRuleReport.None;

    // The tips of the swaps made, by step number - 1.
    private IReadOnlyList<IReadOnlyList<RSipe.Lib.Swaps.MadeSwap>>? _tips;

    // True while the print dialog is open and a swap would show: the page is drawn without swaps then, so paper has the recipe as written.
    private bool _printAsWritten;

    // True when the swaps are off and the checked rules would swap lines: "Show swaps" is offered.
    private bool _swapsAvailable;

    // True when the page opened a variation on its own for the food rules.
    private bool _shownForRules;
    private ApiOutcome? _outcome;

    // The recipe's card, while the recipe loads.
    private RecipeSummary? _known;
    // True when the page drew the card's parts first: the loaded head and tiles then replace them in the same place, with no enter animation.
    private bool _afterKnown;
    // In the recipe's yield unit: for a recipe in batches the pieces, so 2 batches of 25 are 50 and half a batch is 12.5.
    private decimal _servings;
    private int _loadedId;
    // The preview of the dish photo that waits on this device, and the recipe it was looked up for.
    private string? _waitingPhoto;
    private int _waitingFor;
    private int _countedId;
    private string? _scrollToStep;
    private bool _printFailed;
    private bool _pinned;
    private bool _pinBusy;
    private bool _pinFailed;

    // "Add to my recipes": true while the recipe of another member is in the member's own recipes.
    private bool _added;
    private bool _addBusy;
    private bool _addFailed;

    // What a screen reader hears after a pin or a removed variation, which the page only shows.
    private (string Sentence, string Name, string? Lang)? _said;

    // Count the starts and the ends of taps on the add row and on the pin. A load that ran during a tap, or ends while one runs, does not undo it.
    private int _addTaps;
    private int _pinTaps;

    // The recipe of the last tap on each: a load of another recipe (a tap on the timers bar) must not take the tapped state of this one.
    private int _addTapId;
    private int _pinTapId;

    // True when the recipe on screen is the copy kept on the device, because the API could not be reached.
    private bool _fromCopy;
    private bool _disposed;
    // True while a change on the device loads the recipe again.
    private bool _reloading;
    private ShareDialog? _share;
    private CopyVariationsDialog? _copySheet;
    // True after a tap on "shopping list" found it full.
    private bool _shoppingFull;
    private RecipeTopRow? _topRow;
    private string? _returnFocus;
    private RecipeTitle? _title;
    private RecipeWeekAdd? _weekAdd;
    private RecipeNoteSection? _noteSection;

    // The last notes the server took from this page: a load that ran meanwhile does not undo them.
    private (int Id, IReadOnlyList<PersonalNote> Notes)? _savedNotes;

    // The last ratings the server took from this page: a load that ran meanwhile does not undo them.
    private (int Id, RecipeRatingsView? Ratings)? _savedRatings;

    [Parameter]
    public int Id { get; set; }

    // The number the address names (?variation=2), or null; RecipeVariations.Pick turns it into a variation or the original.
    private int? VariationNumber => RecipeText.VariationNumber(VariationInAddress);

    // Read as text: the binder throws for a value that is not a number, such as a damaged link.
    [SupplyParameterFromQuery(Name = "variation")]
    public string? VariationInAddress { get; set; }

    // The page the recipe was opened from (?from=find, RecipeText.KnownFrom): where Back goes, and for "offers" the offer block shows.
    [SupplyParameterFromQuery(Name = "from")]
    public string? FromAddress { get; set; }

    private string? From => RecipeText.KnownFrom(FromAddress);

    // The offer block of this recipe, loaded only when it was opened from the offers page, and how that call ended.
    private RecipeOffersResponse? _offers;
    private ApiOutcome? _offersOutcome;

    private string TimerName => RecipeText.TimerName(_recipe!.Name, _applied?.VariationName);

    // The `lang` of the recipe's own text: the author's language when the original shows, none for a translated copy.
    private string? TextLang => RecipeText.LangOf(_source, _recipe);

    private string? VariationLang => RecipeText.VariationLang(_source, _recipe, _variation);
    private LineLanguages Languages => LineLanguages.For(_source, _recipe, _variation, RecipeText.Language);

    // The "Shown as" line under the picker. A contributed variation credits its maker, as plain text in the second
    // placeholder, so the name keeps its own language span; an author's variation keeps the plain line.
    // With guests, their rules may be why the variation shows, so the line does not name the member's.
    private string ShownAsSentence => ShownContributed is { } contributed
        ? Guests is null
            ? Food["ShownAsBy", NameInSentence.Mark, RecipeText.Author(Text, contributed.CreatorName)]
            : Food["ShownAsGuestsBy", NameInSentence.Mark, RecipeText.Author(Text, contributed.CreatorName)]
        : Guests is null ? Food["ShownAs", NameInSentence.Mark] : Food["ShownAsGuests", NameInSentence.Mark];

    // A recipe opened earlier in this session shows complete in the first render; the server is asked after it (LoadAsync).
    // The memory is empty when the app starts on this page, so a start shows nothing from it (docs/fast-start.md).
    protected override void OnInitialized()
    {
        FoodStore.Changed += OnFoodRulesChanged;
        Swaps.Changed += OnFoodRulesChanged;
        Account.Changed += LoadFoodRules;
        Device.Changed += OnDeviceChanged;
        Photos.Changed += OnPhotosChanged;
        Outbox.Created += OnCreated;
        Wide.Changed += OnWideChanged;
        if (Copies.Remembered(Id) is { } remembered)
        {
            Show(remembered, fromCopy: false);
        }
        SetKnown();
    }

    // What the app knows of the recipe before it loads: its card on the start screen or on the Find page.
    private void SetKnown()
    {
        _known = ListStore.Recipes?.FirstOrDefault(listed => listed.Id == Id) ?? FindSearch.All?.FirstOrDefault(listed => listed.Id == Id);
        _afterKnown = _recipe is null && _known is not null;

        // While it loads, the tab has the recipe's name or the app's, not the page or recipe before.
        if (_recipe is null)
        {
            BrowserPrint.SetTitle(_known?.Name);
        }
    }

    // The loading look with the card's parts, until the recipe or its failure arrives.
    private bool ShowsKnown => _recipe is null && _outcome is null && _known is not null;

    // The tab's title is the recipe's name while this page is open, so "Save as PDF" suggests it as the file name.
    public void Dispose()
    {
        _disposed = true;
        FoodStore.Changed -= OnFoodRulesChanged;
        Swaps.Changed -= OnFoodRulesChanged;
        Account.Changed -= LoadFoodRules;
        Device.Changed -= OnDeviceChanged;
        Photos.Changed -= OnPhotosChanged;
        Outbox.Created -= OnCreated;
        Wide.Changed -= OnWideChanged;
        BrowserPrint.SetTitle(null);
    }

    private void OnWideChanged() => _ = InvokeAsync(StateHasChanged);

    private void OnDeviceChanged() => _ = InvokeAsync(async () =>
    {
        // The save that lay over the recipe was sent or dropped: the recipe is the server's again. One landed save
        // changes the device twice, so a change during the load starts no second one.
        if (!_reloading && _source is { ContentStamp: DeviceView.Waiting } && Device.Find(Id) is not { IsUnsent: true })
        {
            _reloading = true;
            try
            {
                await LoadAsync();
            }
            finally
            {
                _reloading = false;
            }
        }

        StateHasChanged();
    });

    private async Task PickedAsync(bool keptMine)
    {
        await LoadAsync();
        // The choice's buttons go with it, and the focus with them: it goes to the recipe's title.
        if (!_disposed && _recipe is not null && Device.Find(Id)?.Problem != DeviceProblem.Changed)
        {
            StateHasChanged();
            await FocusTitleAsync();
        }
    }

    private void OnPhotosChanged() => _ = InvokeAsync(async () =>
    {
        // The waiting photo landed or was dropped: the recipe's own photo is the server's again.
        var landed = _waitingFor == Id && Photos.Find(Id, Account.MemberId) is null;
        await ShowWaitingPhotoAsync();
        if (landed)
        {
            await LoadAsync();
        }

        StateHasChanged();
    });

    private async Task ShowWaitingPhotoAsync()
    {
        var id = Id;
        if (Photos.Find(id, Account.MemberId) is not { } photo)
        {
            _waitingFor = 0;
            _waitingPhoto = null;
            return;
        }

        var open = await Photos.PreviewAsync(photo);
        if (id != Id || _disposed)
            return;

        _waitingFor = id;
        _waitingPhoto = open?.PreviewUrl;
        StateHasChanged();
    }

    // The new recipe on screen reached the server: the page goes on under the server's id.
    private void OnCreated(int oldId, int newId)
    {
        if (oldId == Id)
        {
            _ = InvokeAsync(() => ShowAs(newId));
        }
    }

    // The same page at another id, with the variation and the hash of the address.
    private void ShowAs(int id)
    {
        var address = new Uri(Navigation.Uri);
        Navigation.NavigateTo($"recipes/{id}{address.Query}{address.Fragment}", new NavigationOptions { ReplaceHistoryEntry = true });
    }

    // The router keeps this page when only the recipe changes, for example after a tap on the timers
    // bar for another recipe: load that recipe.
    protected override async Task OnParametersSetAsync()
    {
        GuestStore.Opened(Id, GuestMarker);
        if (_loadedId != 0 && _loadedId != Id)
        {
            _recipe = null;
            _source = null;
            _printFailed = false;
            _pinFailed = false;
            _deleteFailed = false;
            _said = null;
            _addFailed = false;
            _shoppingFull = false;
            SetKnown();
            await LoadAsync();
        }
        else if (_recipe is not null && (_appliedFor != VariationNumber || _appliedMarker != GuestMarker))
        {
            // The same recipe at another variation or with other guests, for example after a tap on the timers bar. The
            // full list's line was for the old one, so it goes.
            _shoppingFull = false;
            ApplyVariation();
            _scrollToStep = StepIdInAddress();
            // The step is looked up on "All steps": the prep list has only the steps that count as prep.
            if (_scrollToStep is not null)
            {
                _showPrep = false;
            }
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            // The app can start on this page: then this is Blazor's first render.
            StartTimes.RecordOnce();
            await Task.Yield();
            Wide.Start();
            StateHasChanged();
            await LoadAsync();
            return;
        }

        if (_scrollToStep is { } stepId && _recipe is not null)
        {
            _scrollToStep = null;
            await Timers.ScrollToAsync(stepId);
        }
    }

    // Puts the recipe on the page (or, with null, takes it off): the picked variation, the pin, the title of the tab, the servings at the recipe's own yield.
    private void Show(RecipeDetails? source, bool fromCopy)
    {
        _fromCopy = fromCopy;
        // Another recipe opens on "All steps"; the same recipe arriving again (the server's after the offline copy) keeps the tab.
        if (source?.Id != _source?.Id)
        {
            _showPrep = false;
        }
        _source = source;
        _notes = source?.Notes;
        _ratings = source?.Ratings;
        _recipe = source is null ? null : Translations.View(source);
        _pinned = _recipe?.IsPinned ?? false;
        _pinFailed = false;
        // From the recipe as the API sent it: its translated copies are not kept in step with an add.
        _added = source?.IsAdded ?? false;
        _addFailed = false;
        ApplyVariation();
        // A recipe page without a recipe, as after a failed load, has a general name.
        BrowserPrint.SetTitle(_recipe?.Name ?? $"{Text["PageTitleRecipe"]} - RSipe");
        _servings = _recipe?.YieldAmount ?? 1;
        _scrollToStep = StepIdInAddress();
    }

    private async Task LoadAsync()
    {
        _outcome = null;
        _offers = null;
        _offersOutcome = null;
        var id = Id;
        _loadedId = id;
        // An old link to a recipe that was made on this device and has reached the server since.
        if (id < 0 && Device.SentAs(id) is { } sent)
        {
            ShowAs(sent);
            return;
        }

        // Beside the load: the script and the photo's bytes are read only when one waits.
        _ = ShowWaitingPhotoAsync();

        var addTaps = _addTaps;
        var pinTaps = _pinTaps;
        var savedNotes = _savedNotes;
        var savedRatings = _savedRatings;
        // The page does not wait for the rules: the marks come when they arrive (OnFoodRulesChanged).
        LoadFoodRules();

        // The recipe from this session or the offline copy that is current shows before the server answers (docs/features/loading.md).
        // A page that shows a recipe already (a reload) has nothing to add.
        // The call starts first, so reading the copy does not delay it.
        var call = Copies.GetAsync(id);
        // Beside the recipe: its offers, only on a recipe opened from the offers page.
        var offersCall = From == "offers" && id > 0 ? Offers.RecipeOffersAsync(id) : null;
        var known = _recipe is null ? Copies.Remembered(id) ?? await Copies.CurrentCopyAsync(id) : null;
        if (id != Id || _disposed)
            return;

        if (known is not null)
        {
            Show(known, fromCopy: false);
            StateHasChanged();
            await PrepareTimersAsync();
        }

        var result = await call;
        // Another recipe was opened while this one loaded (a tap on the timers bar): its load wins. A page that
        // closed meanwhile must not set the title of the page that follows it.
        if (id != Id || _disposed)
            return;

        var addedNow = _added;
        var pinnedNow = _pinned;
        if (_source is { } shown && shown.Id == id && RecipeCopies.KeepsShown(shown, result))
        {
            // The recipe on screen is the server's too, or the server can't be reached: it stays, at the servings and the variation
            // the cook has picked. Only a copy that stands in for a failed call says so.
            _outcome = ApiOutcome.Ok;
            _fromCopy = result.FromCopy || result.Value is null;
            // The kept recipe may come from an older answer: what the server says about the add and the pin stands.
            if (!result.FromCopy && result.Value is { } answer)
            {
                _added = answer.IsAdded;
                _pinned = answer.IsPinned;
                // The same for the notes and the ratings: a groupmate's may be newer than the kept recipe.
                _notes = answer.Notes;
                _ratings = answer.Ratings;
            }
        }
        else
        {
            _outcome = result.Outcome;
            Show(result.Value, result.FromCopy);
        }

        if (_savedNotes != savedNotes && _savedNotes is (var savedId, var notes) && savedId == id)
        {
            NotesChanged(savedId, notes);
        }

        if (_savedRatings != savedRatings && _savedRatings is (var ratedId, var ratings) && ratedId == id)
        {
            RatingsChanged(ratedId, ratings);
        }

        // A tap on the add row or the pin started or ended since this load began, or one is still running: the server may have read the
        // recipe before the tap, so the tapped state stays (when the tap was on this recipe).
        if ((addTaps != _addTaps || _addBusy) && _addTapId == id)
        {
            _added = addedNow;
        }

        if ((pinTaps != _pinTaps || _pinBusy) && _pinTapId == id)
        {
            _pinned = pinnedNow;
        }
        else if (!result.FromCopy && result.Value is { } server)
        {
            // A kept copy takes the list's pin, so the list takes the server's: the next opening shows it.
            ListStore.SetPinned(id, server.IsPinned);
        }
        StateHasChanged();

        // One count per opening, after the page shows: a reload of the same recipe (a removed variation) is not
        // another opening. The call is not retried and shows nothing when it fails. A recipe opened from its copy,
        // or kept on screen after a failed call, is not counted yet: the API can't be reached. The first reload
        // that the server answers counts it.
        if (_recipe is not null && _countedId != id)
        {
            ListStore.Change(id, listed => listed with { LastOpenedAt = DateTime.UtcNow });
            if (!result.FromCopy && result.Value is not null && id > 0)
            {
                _countedId = id;
                _ = Recipes.CountViewAsync(id);
            }
        }

        // The offers come once the recipe is on screen: a slow call must not keep the whole recipe off it.
        if (offersCall is not null && !await ShowOffersAsync(id, offersCall))
        {
            return;
        }

        await PrepareTimersAsync();
    }

    // The connection is back: the offers are asked again.
    private Task ReloadOffersAsync() =>
        From == "offers" && _recipe is not null ? ShowOffersAsync(Id, Offers.RecipeOffersAsync(Id)) : Task.CompletedTask;

    // Applies the answer of an offers call when the recipe it was sent for is still on screen. False when it is not.
    private async Task<bool> ShowOffersAsync(int id, Task<ApiResult<RecipeOffersResponse>> call)
    {
        var offers = await call;
        if (id != Id || _disposed)
        {
            return false;
        }

        _offersOutcome = offers.Outcome;
        _offers = offers.IsOk ? offers.Value : null;
        StateHasChanged();
        return true;
    }

    // A recipe with a step, in the recipe or in a variation: load the script now, so the tap on a timer's
    // Start, or on the recipe's Start, can wake the audio and take the screen lock inside the tap.
    private async Task PrepareTimersAsync()
    {
        if (_recipe is { } recipe && (recipe.Steps.Count > 0 || recipe.Variations.Any(variation => variation.Steps.Count > 0) || recipe.ContributedVariations.Any(contributed => contributed.Variation.Steps.Count > 0)))
        {
            await Timers.PrepareAsync();
        }
    }

    // "step-4" for an address ending in #step-4, else null.
    private string? StepIdInAddress()
    {
        var fragment = new Uri(Navigation.Uri).Fragment;
        return fragment.StartsWith("#step-", StringComparison.Ordinal) ? fragment[1..] : null;
    }
}

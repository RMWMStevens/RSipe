using Microsoft.AspNetCore.Components;
using RSipe.Client.Components;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Pages;

/// <summary>
/// What the start screen and the Find page share: the search field and filters sheet, the search call after a pause,
/// and what shows while the answer is on its way or failed. A page gives its own search state, sort and list.
/// </summary>
public abstract class RecipeSearchPage : ComponentBase, IDisposable
{
    // The first render draws only the cards a phone screen holds, so a long list doesn't slow the
    // start (docs/fast-start.md, rule 1); the rest follow right after it.
    protected const int FirstRenderCards = 10;

    // The pause after the last key or filter change before the search call goes out.
    private static readonly TimeSpan SearchPause = TimeSpan.FromMilliseconds(300);

    private bool _focusSearch;
    private bool _focusTitle;
    private CancellationTokenSource? _pause;
    // Ends the retry loops when the page goes.
    private readonly CancellationTokenSource _stop = new();
    private bool _listRetrying;
    private bool _searchRetrying;

    [Inject]
    protected RecipeApi Recipes { get; set; } = default!;

    [Inject]
    protected ApiStatus Api { get; set; } = default!;

    [Inject]
    protected StartTimeStore StartTimes { get; set; } = default!;

    [Inject]
    protected FoodRulesStore FoodStore { get; set; } = default!;

    [Inject]
    protected EatingChoice Eating { get; set; } = default!;

    [Inject]
    protected WideScreen Wide { get; set; } = default!;

    [Inject]
    private AccountApi AccountCalls { get; set; } = default!;

    [Inject]
    private AccountStore Member { get; set; } = default!;

    /// <summary>The page's search text, filters and results.</summary>
    protected abstract RecipeSearchState Search { get; }

    /// <summary>The page's own order.</summary>
    protected abstract RecipeSortChoice SortChoice { get; }

    /// <summary>
    /// The list the device has for the page, whose name matches show before the server answers and after it failed;
    /// <see langword="null"/> when the page has none.
    /// </summary>
    protected abstract IReadOnlyList<RecipeSummary>? DeviceRecipes { get; }

    protected RecipeSearchBar? Bar { get; set; }

    protected ElementReference SearchButton { get; set; }

    /// <summary>The page's h1, which holds the count of its recipes.</summary>
    protected ElementReference Title { get; set; }

    protected RecipeFiltersMenu? FiltersMenu { get; set; }

    // How many recipes the search shows, or null while no search is on or the query has no answer.
    protected int? ResultCount => Searching && !Search.Waiting && Search.Results is { } results ? Shown(results, answered: true).Count : null;

    /// <summary>True when the member's order is "Suggested".</summary>
    protected bool Suggested => SortChoice.Value == RecipeSortBy.Suggested;

    // True when "Suggested" can be worked out: the list came from the server, so it has its marks, and the food rules did not fail.
    private bool CanSuggest(bool answered) => answered && !FoodStore.LoadFailed;

    /// <summary>
    /// The recipes of <paramref name="recipes"/> the page shows: under "Suggested" only the ones that fit everyone eating,
    /// and then the ones <see cref="Narrowed"/> keeps.
    /// </summary>
    /// <param name="recipes">A list or search results.</param>
    /// <param name="answered">True when the server answered <paramref name="recipes"/> for who's eating now.</param>
    protected IReadOnlyList<RecipeSummary> Shown(IReadOnlyList<RecipeSummary> recipes, bool answered) =>
        Narrowed(Suggested && CanSuggest(answered) ? RecipeSorter.Fitting(recipes) : recipes);

    /// <summary>A page's own pick of whose recipes show (the start screen's All, Mine or Others). By default every recipe stays.</summary>
    protected virtual IReadOnlyList<RecipeSummary> Narrowed(IReadOnlyList<RecipeSummary> recipes) => recipes;

    /// <summary>True when the page needs the food rules: "Suggested" says why it could not be applied, from them.</summary>
    protected virtual bool NeedsRules => Suggested;

    /// <summary>Loads the food rules when the page needs them. A failed load is told by the rules' own notice.</summary>
    protected void LoadRulesIfNeeded()
    {
        if (NeedsRules && Member.IsSignedIn)
        {
            _ = FoodStore.EnsureLoadedAsync(AccountCalls);
        }
    }

    /// <summary>True from the first render on: the cards past the first screenful are drawn then.</summary>
    protected bool Started { get; private set; }

    protected bool Disposed { get; private set; }

    // True while a search text or a filter is on: the page then shows the search results.
    protected bool Searching => Search.Query.IsActive;

    protected abstract Task LoadListAsync();

    /// <summary>A call for the list or a search got a 401: the page ends the session as it does for its list call.</summary>
    /// <returns>True when the member is signed out now.</returns>
    protected abstract Task<bool> OnSessionEndedAsync();

    protected override void OnInitialized()
    {
        Api.Changed += OnApiChanged;
        FoodStore.Changed += OnRulesChanged;
        Wide.Changed += OnWideChanged;
        // Who is signed in can become known after the list has answered.
        Member.Changed += LoadRulesIfNeeded;
    }

    public virtual void Dispose()
    {
        Disposed = true;
        _stop.Cancel();
        _stop.Dispose();
        CancelPause();
        Api.Changed -= OnApiChanged;
        FoodStore.Changed -= OnRulesChanged;
        Wide.Changed -= OnWideChanged;
        Member.Changed -= LoadRulesIfNeeded;
    }

    private void OnRulesChanged() => _ = InvokeAsync(StateHasChanged);

    private void OnWideChanged() => _ = InvokeAsync(StateHasChanged);

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusSearch && Bar is not null)
        {
            // The field has just opened: the member can type at once.
            _focusSearch = false;
            await Bar.FocusFieldAsync();
        }

        if (_focusTitle)
        {
            _focusTitle = false;
            await Title.FocusAsync();
        }

        if (!firstRender)
            return;

        // The app can start on this page: then this is Blazor's first render.
        StartTimes.RecordOnce();
        // Lets the browser show the first screen before the other cards, the HTTP and the JSON work.
        await Task.Yield();
        Started = true;
        // The size subscription is JS, so it starts only after the first screen is on the browser.
        Wide.Start();
        StateHasChanged();
        // A search kept from before (Back from a recipe) is asked again, so it is fresh.
        await Task.WhenAll(LoadListAsync(), Searching ? SearchAsync() : Task.CompletedTask);
        LoadRulesIfNeeded();
    }

    // The search button: opens the field and puts the focus in it, or closes it and removes the search text,
    // because a hidden field with a search on would filter the list with nothing on screen saying why.
    protected void ToggleSearch()
    {
        if (Search.SearchOpen)
        {
            CloseSearch();
            return;
        }

        Search.SearchOpen = true;
        _focusSearch = true;
    }

    // Escape in the empty field: it closes, and the focus goes back to the search button.
    protected async Task CloseSearchFromKeyAsync()
    {
        CloseSearch();
        await SearchButton.FocusAsync();
    }

    private void CloseSearch()
    {
        Search.SearchOpen = false;
        if (Search.Text.Length == 0)
            return;

        Search.Text = "";
        OnQueryChanged();
    }

    // "Show {n} recipes" closed the filters sheet, or a filter chip went away: the title, which holds the count, gets
    // the focus once the page has drawn again.
    protected void FocusTitleAfterRender()
    {
        _focusTitle = true;
        TitleClass = "title-ring";
    }

    /// <summary>
    /// The title's extra class when the page itself puts the focus on it after a filter action: a keyboard user then sees
    /// the focus there. A title without it shows no focus ring, so the focus the app gives a title on navigation is not seen.
    /// </summary>
    protected string? TitleClass { get; private set; }

    // A search text or a filter changed: the search call goes out after a pause with no further change.
    protected void OnQueryChanged()
    {
        CancelPause();
        // Drops an answer that is still on its way for the older query.
        Search.NextRequest();
        Search.Failed = false;
        Search.Corrections = [];
        Search.Waiting = Searching;
        if (!Searching)
        {
            Search.Results = null;
            return;
        }

        // A search text alone: the device's name matches show at once, so the answer to an older text goes.
        if (Search.Query.FilterCount == 0 && DeviceRecipes is not null)
        {
            Search.Results = null;
        }

        var pause = _pause = new CancellationTokenSource();
        _ = SearchAfterPauseAsync(pause.Token);
    }

    private async Task SearchAfterPauseAsync(CancellationToken cancellationToken)
    {
        try
        {
            await Task.Delay(SearchPause, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        await SearchAsync();
    }

    protected async Task SearchAsync()
    {
        var request = Search.NextRequest();
        var result = await Recipes.ListAsync(Search.Query);
        // A newer search or a clear came after this one: its answer is the one that counts.
        if (request != Search.Request)
            return;

        switch (result.Outcome)
        {
            case ApiOutcome.Ok:
                Search.Results = result.Value!.Recipes;
                Search.Corrections = result.Value.Corrections;
                Search.Failed = false;
                break;
            case ApiOutcome.SignedOut:
                // The session ended: the page's own list call gets the same 401 and signs the page out.
                var signedOut = await OnSessionEndedAsync();
                if (request != Search.Request)
                    return;
                // When that call is not a 401, the session is back: the search shows its failure and is asked again on the
                // `RetryLoop` schedule, when the member changes the query, or when the health check answers again (`OnApiChanged`).
                Search.Failed = !signedOut;
                Search.Results = null;
                // The corrections of an earlier answer are stale now; the bar would show their line over the failure.
                Search.Corrections = [];
                break;
            default:
                // No cards of an older query under the new chips.
                Search.Results = null;
                Search.Corrections = [];
                Search.Failed = true;
                break;
        }

        Search.Waiting = false;
        if (!Disposed)
        {
            StateHasChanged();
            if (Search.Failed)
            {
                RetrySearchLater();
            }
        }
    }

    protected void ClearAll()
    {
        CancelPause();
        Search.Clear();
    }

    private void CancelPause()
    {
        _pause?.Cancel();
        _pause?.Dispose();
        _pause = null;
    }

    /// <summary>True when the last call for the list failed: the page loads it again on the <see cref="RetryLoop"/> schedule.</summary>
    protected bool ListFailed { get; set; }

    /// <summary>
    /// The page's list call failed: loads it again on the <see cref="RetryLoop"/> schedule until it works. The page has no
    /// Try again button for it. Does nothing while a loop runs, and the loop stops while the API is unreachable: the next
    /// good health check loads the list (<see cref="OnApiChanged"/>).
    /// </summary>
    protected void RetryListLater()
    {
        if (_listRetrying || Disposed)
            return;

        _listRetrying = true;
        _ = KeepTryingAsync(() => ListFailed, LoadListAsync, () => _listRetrying = false);
    }

    // The same for the search, which has its own failure flag.
    private void RetrySearchLater()
    {
        if (_searchRetrying || Disposed || !Searching)
            return;

        _searchRetrying = true;
        _ = KeepTryingAsync(() => Search.Failed && Searching, SearchAsync, () => _searchRetrying = false);
    }

    // Runs in the background, so nobody awaits it: an unexpected error is reported (without the error bar) instead of lost.
    private async Task KeepTryingAsync(Func<bool> failed, Func<Task> load, Action done)
    {
        try
        {
            await RetryLoop.WhileFailedAsync(failed, () => InvokeAsync(load), () => Api.IsUnreachable, _stop.Token);
        }
        catch (Exception exception)
        {
            ClientErrorLogger.ReportHandled($"Asking for the recipes again failed unexpectedly: {exception.Message}", exception.ToString());
        }
        finally
        {
            done();
        }
    }

    // Redraws on each change of the connection, so a page's own offline markup (Find) follows at once. Loads the
    // list again, and the search, when the API answers after it could not be reached.
    private void OnApiChanged()
    {
        _ = InvokeAsync(StateHasChanged);
        if (Api.IsUnreachable)
            return;

        if (ListFailed)
        {
            _ = InvokeAsync(LoadListAsync);
        }
        if (Search.Failed && Searching)
        {
            _ = InvokeAsync(SearchAsync);
        }
    }

    // The recipes of the list on the device that match the search: their names while the server has not answered, and,
    // after a failed search, also the filters a summary can check. Only reads the list: nothing is stored or called.
    protected IReadOnlyList<RecipeSummary> DeviceMatches()
    {
        if (DeviceRecipes is not { } recipes)
            return [];

        return Search.Failed ? RecipeLocalSearch.Offline(recipes, Search.Query) : RecipeLocalSearch.NameMatches(recipes, Search.Query);
    }

    // The list in the member's order. While "Suggested" can't be applied, it is newest first. "Suggested" counts the
    // last 4 weeks from the device's day.
    protected IReadOnlyList<RecipeSummary> Ordered(IReadOnlyList<RecipeSummary> recipes, IReadOnlyList<string>? words, bool answered) =>
        RecipeSorter.Order(Shown(recipes, answered), Suggested && !CanSuggest(answered) ? RecipeSortBy.Newest : SortChoice.Value, BrowserToday.Get(), words);

    protected void OnSortPicked(RecipeSortBy sort)
    {
        SortChoice.Value = sort;
        LoadRulesIfNeeded();
    }
}

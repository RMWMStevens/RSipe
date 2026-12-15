using Microsoft.AspNetCore.Components;
using RSipe.Client.Components;
using RSipe.Client.Services;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Pages;

/// <summary>
/// What the start screen and the Find page share: the search field and filters popover, the search call after a pause,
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
    private CancellationTokenSource? _pause;

    [Inject]
    protected RecipeApi Recipes { get; set; } = default!;

    [Inject]
    protected ApiStatus Api { get; set; } = default!;

    [Inject]
    protected StartTimeStore StartTimes { get; set; } = default!;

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

    protected RecipeFiltersMenu? FiltersMenu { get; set; }

    // How many recipes the search found, or null while no search is on or before the first answer.
    protected int? ResultCount => Searching ? Search.Results?.Count : null;

    /// <summary>True from the first render on: the cards past the first screenful are drawn then.</summary>
    protected bool Started { get; private set; }

    protected bool Disposed { get; private set; }

    // True while a search text or a filter is on: the page then shows the search results.
    protected bool Searching => Search.Query.IsActive;

    protected abstract Task LoadListAsync();

    /// <summary>A call for the list or a search got a 401: the page ends the session as it does for its list call.</summary>
    /// <returns>True when the member is signed out now.</returns>
    protected abstract Task<bool> OnSessionEndedAsync();

    protected override void OnInitialized() => Api.Changed += OnApiChanged;

    public virtual void Dispose()
    {
        Disposed = true;
        CancelPause();
        Api.Changed -= OnApiChanged;
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (_focusSearch && Bar is not null)
        {
            // The field has just opened: the member can type at once.
            _focusSearch = false;
            await Bar.FocusFieldAsync();
        }

        if (!firstRender)
            return;

        // The app can start on this page: then this is Blazor's first render.
        StartTimes.RecordOnce();
        // Lets the browser show the first screen before the other cards, the HTTP and the JSON work.
        await Task.Yield();
        Started = true;
        StateHasChanged();
        // A search kept from before (Back from a recipe) is asked again, so it is fresh.
        await Task.WhenAll(LoadListAsync(), Searching ? SearchAsync() : Task.CompletedTask);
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

    // "Show {n} recipes" closed the filters popover: the count gets the focus.
    protected void OnFiltersShown() => Bar?.FocusStatusAfterRender();

    // A search text or a filter changed: the search call goes out after a pause with no further change.
    protected void OnQueryChanged()
    {
        CancelPause();
        // Drops an answer that is still on its way for the older query.
        Search.NextRequest();
        Search.Failed = false;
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
                Search.Results = result.Value;
                Search.Failed = false;
                break;
            case ApiOutcome.SignedOut:
                // The session ended: the page's own list call gets the same 401 and signs the page out.
                var signedOut = await OnSessionEndedAsync();
                if (request != Search.Request)
                    return;
                // When that call is not a 401, the session is back: the search shows its failure until the
                // member changes the query or the health check answers again (`OnApiChanged`).
                Search.Failed = !signedOut;
                Search.Results = null;
                break;
            default:
                // No cards of an older query under the new chips.
                Search.Results = null;
                Search.Failed = true;
                break;
        }

        if (!Disposed)
        {
            StateHasChanged();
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

    /// <summary>True when the last call for the list failed: the page loads it again once the API answers.</summary>
    protected bool ListFailed { get; set; }

    // Loads the list again, and the search, when the API answers after it could not be reached.
    private void OnApiChanged()
    {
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

    // The list in the member's order.
    protected IReadOnlyList<RecipeSummary> Ordered(IReadOnlyList<RecipeSummary> recipes, IReadOnlyList<string>? words) =>
        RecipeSorter.Order(recipes, SortChoice.Value, words);

    protected void OnSortPicked(RecipeSortBy sort) => SortChoice.Value = sort;
}

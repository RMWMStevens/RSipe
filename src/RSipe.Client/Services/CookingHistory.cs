using Microsoft.AspNetCore.Components;

namespace RSipe.Client.Services;

/// <summary>The browser calls <see cref="CookingHistory"/> makes, so a test can stand in for the browser.</summary>
public interface ICookingBrowser
{
    /// <summary>The state of the current history entry, or null (<c>BrowserHistory.EntryState</c>).</summary>
    string? EntryState();

    /// <summary>The same as the browser's Back button.</summary>
    void Back();

    /// <summary>The same as <c>history.go(delta)</c>.</summary>
    void Go(int delta);
}

/// <summary>The real browser, through <see cref="BrowserHistory"/>.</summary>
internal sealed class CookingBrowser : ICookingBrowser
{
    public string? EntryState() => BrowserHistory.EntryState();

    public void Back() => BrowserHistory.Back();

    public void Go(int delta) => BrowserHistory.Go(delta);
}

/// <summary>What a move in the browser's history means for the cooking page's screen.</summary>
public enum HistoryMove
{
    /// <summary>Nothing changes on the screen.</summary>
    None,

    /// <summary>Forward onto the "All steps" entry.</summary>
    EnteredOverview,

    /// <summary>Back from the "All steps" entry: the step the cook was on.</summary>
    LeftOverview,
}

/// <summary>
/// The history entries of cooking mode (CookingPage.razor, docs/features/cooking-mode.md). A move between screens changes
/// the page's state only, so the address stays and the phone's Back leaves cooking mode. "All steps" is the one exception:
/// it is its own history entry at the same address, so Back and the X return to the step. This class keeps the state of that
/// entry and leaves the page by the right number of Back steps.
/// </summary>
/// <param name="navigation">The router's navigation manager.</param>
/// <param name="recipePageAddress">The address of the recipe page this cooking page belongs to, relative to the base.</param>
/// <param name="browser">The browser's history calls; null for the real browser (a test passes its own).</param>
public sealed class CookingHistory(NavigationManager navigation, Func<string> recipePageAddress, ICookingBrowser? browser = null)
{
    private readonly ICookingBrowser _browser = browser ?? new CookingBrowser();

    // The state of the "All steps" history entry (CookingStore.Overview...) while that entry is on top, else null.
    private string? _overviewState;

    // The address that entry was made at, so a move to another page is not taken for a Back.
    private string? _overviewAddress;

    // Close on "All steps" whose cook's entry is not known to follow the recipe page: the recipe page replaces that entry once "All steps" is popped.
    private bool _replaceAfterPop;

    // Start popped an "All steps" entry and no move has come back yet: a second Start (the server's copy opens after the device's) must not pop again.
    private bool _popPending;

    /// <summary>True once Close has started: a second call does nothing, because it would go back once more.</summary>
    public bool Closing { get; private set; }

    /// <summary>True while the "All steps" entry is on top of the history.</summary>
    public bool OnOverviewEntry => _overviewState is not null;

    // The state of the current history entry. After a reload Blazor has none until the first move, so the browser's is read.
    private string? EntryState => navigation.HistoryEntryState ?? _browser.EntryState();

    /// <summary>
    /// Starts at the page's current address. A kept "All steps" screen that opens from "Start" has no entry of its own yet:
    /// it gets one at once. After a reload the entry that is there is known from the browser's state: an "All steps" entry
    /// under a kept "All steps" screen is taken over, and under any other screen it is taken off.
    /// </summary>
    public void Start(bool onOverview)
    {
        _overviewState = null;
        _overviewAddress = navigation.Uri;
        var state = EntryState;
        if (IsOverviewState(state))
        {
            if (onOverview)
            {
                _overviewState = state;
            }
            else if (!_popPending)
            {
                _popPending = true;
                PopOverview();
            }
        }
        else if (onOverview && state == CookingStore.FromRecipePage)
        {
            PushOverview();
        }
    }

    /// <summary>
    /// "All steps" is its own history entry at the same address, so the phone's Back button comes back to the step.
    /// One entry only: it is popped again when the cook leaves the overview any other way.
    /// </summary>
    public void PushOverview()
    {
        _overviewState = EntryState == CookingStore.FromRecipePage ? CookingStore.OverviewFromRecipePage : CookingStore.OverviewNotFromRecipePage;
        _overviewAddress = navigation.Uri;
        navigation.NavigateTo(_overviewAddress, new NavigationOptions { HistoryEntryState = _overviewState });
    }

    /// <summary>Takes the "All steps" entry off the history, when the cook leaves the overview by the page's own control.</summary>
    public void PopOverview()
    {
        // Cleared first, so the Back below is not taken for the cook's own Back (Moved).
        _overviewState = null;
        _browser.Back();
    }

    /// <summary>
    /// A move in the history that the page did not make: the Back button or the Forward button on the "All steps" entry.
    /// Returns what the page must show.
    /// </summary>
    /// <param name="location">The address that the router went to.</param>
    public HistoryMove Moved(string location)
    {
        _popPending = false;
        if (location != _overviewAddress)
            return HistoryMove.None;

        var state = EntryState;

        // The "All steps" entry is popped (by Close): the cook's entry is on top, and it is replaced at this point.
        if (_replaceAfterPop && !IsOverviewState(state))
        {
            _replaceAfterPop = false;
            ReplaceWithRecipePage();
            return HistoryMove.None;
        }

        var onOverviewEntry = IsOverviewState(state);
        if (onOverviewEntry == OnOverviewEntry)
            return HistoryMove.None;

        _overviewState = onOverviewEntry ? state : null;
        return onOverviewEntry ? HistoryMove.EnteredOverview : HistoryMove.LeftOverview;
    }

    /// <summary>
    /// Leaves cooking mode (the X on the ingredients or a step, "Finish", a recipe with no steps). After "Start" the recipe
    /// page is the entry before this one, so Close is the phone's Back: the recipe page stays in the history once. On "All
    /// steps" after "Start" there is one more entry on top, so it goes back two. On "All steps" with another entry it pops
    /// that entry, then replaces the cook's entry. Else (a typed address) the page before this one is not known to be the
    /// recipe page, so the address is replaced.
    /// </summary>
    public void Close()
    {
        if (Closing)
            return;

        Closing = true;
        if (_overviewState == CookingStore.OverviewFromRecipePage)
        {
            _overviewState = null;
            _browser.Go(-2);
        }
        else if (_overviewState is not null)
        {
            // The entry before the "All steps" one is not known to be the recipe page: pop "All steps", then replace the cook's entry.
            _replaceAfterPop = true;
            PopOverview();
        }
        else if (EntryState == CookingStore.FromRecipePage)
        {
            _browser.Back();
        }
        else
        {
            ReplaceWithRecipePage();
        }
    }

    private static bool IsOverviewState(string? state) => state is CookingStore.OverviewNotFromRecipePage or CookingStore.OverviewFromRecipePage;

    private void ReplaceWithRecipePage() => navigation.NavigateTo(recipePageAddress(), replace: true);
}

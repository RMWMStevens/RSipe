using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace RSipe.Client.Components;

/// <summary>
/// The open, close, focus and Back code of a popup menu: a button that opens a .popup-menu with a backdrop, or a sheet. The
/// markup puts <see cref="Button"/> on the button, calls <see cref="Toggle"/> from its click and <see cref="Close"/> from the
/// backdrop's click or the sheet's OnClose. A .popup-menu also puts the focus and key handlers on its wrapper; a sheet is a
/// modal dialog and needs none. While the menu is open it has a history entry (<see cref="PopupHistory"/>), so the phone's
/// Back button closes it. Opening runs no JS call here, so a menu is in the first render (docs/fast-start.md).
/// </summary>
public abstract class PopupMenuBase : ComponentBase, IDisposable
{
    private PopupHistory _history = default!;
    private FocusTarget _focusAfterRender;

    private enum FocusTarget
    {
        None,
        Opened,
        Button,
    }

    /// <summary>The button that opens the menu: it gets the focus back when the menu closes.</summary>
    protected ElementReference Button;

    /// <summary>True while the menu is open.</summary>
    protected bool IsOpen { get; private set; }

    /// <summary>True while the focus is on the button or in the menu.</summary>
    protected bool FocusInside { get; set; }

    [Inject]
    private NavigationManager Navigation { get; set; } = default!;

    /// <summary>Puts the focus on the row that gets it when the menu opens. A sheet sets its own focus.</summary>
    protected virtual ValueTask FocusOnOpenAsync() => ValueTask.CompletedTask;

    /// <summary>Runs when the menu opens, before it renders. A menu with its own state resets it here.</summary>
    protected virtual void OnOpening()
    {
    }

    protected override void OnInitialized() => _history = new PopupHistory(Navigation, BackClosed);

    public virtual void Dispose() => _history.Dispose();

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // After the render, so the element exists.
        var target = _focusAfterRender;
        _focusAfterRender = FocusTarget.None;
        if (target == FocusTarget.Opened)
        {
            await FocusOnOpenAsync();
        }
        else if (target == FocusTarget.Button)
        {
            // After the key's other events: a focus move within Enter's keydown would send its
            // keypress to the button, which would open the menu again.
            await Task.Yield();
            await Button.FocusAsync();
        }
    }

    protected void Toggle()
    {
        if (IsOpen)
        {
            Dismiss();
            return;
        }

        OnOpening();
        IsOpen = true;
        _history.Open();
        // Also after a tap: with the focus inside the menu, Tab away closes it, through OnFocusOutAsync.
        _focusAfterRender = FocusTarget.Opened;
    }

    /// <summary>Closes the menu and puts the focus on the button.</summary>
    protected void Close()
    {
        Dismiss();
        _focusAfterRender = FocusTarget.Button;
    }

    /// <summary>
    /// Closes the menu, puts the focus on the button, then runs <paramref name="action"/>. The row that was picked is gone by
    /// then, and a modal dialog that the action opens gives the focus back to the element that had it before, so the button must have it.
    /// The Back that takes the menu's entry off is not waited for, so an action that moves to another address at once could run
    /// before it lands. No action does that today: add a wait first if one must.
    /// </summary>
    protected async Task PickAsync(EventCallback action)
    {
        Dismiss();
        await Task.Yield();
        await Button.FocusAsync();
        await action.InvokeAsync();
    }

    /// <summary>Closes the menu and takes its history entry off, and leaves the focus where it is.</summary>
    protected void Dismiss()
    {
        IsOpen = false;
        _history.Close();
    }

    protected void OnKeyDown(KeyboardEventArgs args)
    {
        if (IsOpen && args.Key == "Escape")
        {
            Close();
        }
    }

    protected void OnFocusIn() => FocusInside = true;

    // Focus that leaves the wrapper (Tab away) closes the menu, so the open menu never covers the
    // element with the focus. Focus that moves inside the wrapper sends focusout, then focusin:
    // after the yield, focusin has run.
    protected async Task OnFocusOutAsync()
    {
        FocusInside = false;
        await Task.Yield();
        if (!FocusInside && IsOpen)
        {
            Dismiss();
        }
    }

    // The phone's Back button took the menu's history entry: the menu closes and the focus goes back to its button.
    private void BackClosed()
    {
        IsOpen = false;
        _focusAfterRender = FocusTarget.Button;
        InvokeAsync(StateHasChanged);
    }
}

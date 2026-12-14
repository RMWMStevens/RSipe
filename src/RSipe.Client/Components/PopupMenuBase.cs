using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace RSipe.Client.Components;

/// <summary>
/// The open, close and focus code of a popup menu: a button that opens a .popup-menu with a backdrop. The page's markup
/// puts <see cref="Button"/> on the button, calls <see cref="Toggle"/> from its click, <see cref="Close"/> from the
/// backdrop's click, and the focus and key handlers on the wrapper. It runs no JS call, so a menu is in the first render
/// (docs/fast-start.md).
/// </summary>
public abstract class PopupMenuBase : ComponentBase
{
    private bool _focusInside;
    private FocusTarget _focusAfterRender;

    private enum FocusTarget
    {
        None,
        First,
        Button,
    }

    /// <summary>The button that opens the menu: it gets the focus back when the menu closes.</summary>
    protected ElementReference Button;

    /// <summary>True while the menu is open.</summary>
    protected bool IsOpen { get; set; }

    /// <summary>Puts the focus on the menu's first row when it opens.</summary>
    protected abstract ValueTask FocusFirstAsync();

    /// <summary>Runs when the menu opens, before it renders. A menu with its own state resets it here.</summary>
    protected virtual void OnOpening()
    {
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // After the render, so the element exists.
        var target = _focusAfterRender;
        _focusAfterRender = FocusTarget.None;
        if (target == FocusTarget.First)
        {
            await FocusFirstAsync();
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
            IsOpen = false;
            return;
        }

        OnOpening();
        IsOpen = true;
        // Also after a tap: with the focus inside the menu, Tab away closes it, through OnFocusOutAsync.
        _focusAfterRender = FocusTarget.First;
    }

    /// <summary>Closes the menu and puts the focus on the button.</summary>
    protected void Close()
    {
        IsOpen = false;
        _focusAfterRender = FocusTarget.Button;
    }

    protected void OnKeyDown(KeyboardEventArgs args)
    {
        if (IsOpen && args.Key == "Escape")
        {
            Close();
        }
    }

    protected void OnFocusIn() => _focusInside = true;

    // Focus that leaves the wrapper (Tab away) closes the menu, so the open menu never covers the
    // element with the focus. Focus that moves inside the wrapper sends focusout, then focusin:
    // after the yield, focusin has run.
    protected async Task OnFocusOutAsync()
    {
        _focusInside = false;
        await Task.Yield();
        if (!_focusInside && IsOpen)
        {
            IsOpen = false;
        }
    }
}

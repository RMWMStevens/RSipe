using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Routing;
using RSipe.Client.Services;

namespace RSipe.Client.Components;

/// <summary>
/// Gives an open popup menu its own history entry, at the same address, so the phone's Back button closes the menu
/// and stays on the page. Opening pushes the entry. A menu that closes any other way (a pick, Escape, a tap outside,
/// Tab away) takes the entry off again with a Back, so a closed menu leaves no extra entry. This is the same way
/// cooking mode's "All steps" works. Opening runs no script call: only closing does, so the menu stays in the first render.
/// </summary>
public sealed class PopupHistory : IDisposable
{
    // A reload keeps an open menu's entry. js/app.js takes it off at the start by this same string: change both together.
    private const string State = "popup-menu";

    private readonly NavigationManager _navigation;
    private readonly Action _closedByBack;
    private string? _address;

    /// <param name="navigation">The app's navigation.</param>
    /// <param name="closedByBack">Called when Back (or another move in the history) took the entry away: the menu closes.</param>
    public PopupHistory(NavigationManager navigation, Action closedByBack)
    {
        _navigation = navigation;
        _closedByBack = closedByBack;
        _navigation.LocationChanged += OnLocationChanged;
    }

    /// <summary>The menu opened: pushes its entry.</summary>
    public void Open()
    {
        if (_address is not null)
            return;

        // Without the #fragment: Blazor scrolls to the element of a fragment when it pushes such an address.
        var uri = _navigation.Uri;
        var fragment = uri.IndexOf('#');
        _address = fragment < 0 ? uri : uri[..fragment];
        _navigation.NavigateTo(_address, new NavigationOptions { HistoryEntryState = State });
    }

    /// <summary>The menu closed another way than Back: takes its entry off.</summary>
    public void Close()
    {
        if (_address is null)
            return;

        // Cleared first, so the move below is not taken for the Back button.
        _address = null;
        BrowserHistory.Back();
    }

    /// <summary>
    /// The menu is removed. When it is still open on its own entry (the page took it away with no move), the entry
    /// comes off. After a move to another address the entry is not on top, so nothing is taken off.
    /// </summary>
    public void Dispose()
    {
        _navigation.LocationChanged -= OnLocationChanged;
        if (_address is not null && _navigation.Uri == _address && _navigation.HistoryEntryState == State)
        {
            Close();
        }
    }

    private void OnLocationChanged(object? sender, LocationChangedEventArgs e)
    {
        // The push of this menu's own entry.
        if (_address is null || (e.Location == _address && _navigation.HistoryEntryState == State))
            return;

        _address = null;
        _closedByBack();
    }
}

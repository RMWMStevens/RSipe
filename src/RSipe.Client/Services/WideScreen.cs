using Microsoft.JSInterop;

namespace RSipe.Client.Services;

/// <summary>
/// Knows whether the window is wide: the size of <c>css/wide-layout.css</c> (at least 840 px wide and 480 px tall). The recipe
/// lists, recipe page, type picker and admin Ingredients page use it to move or replace markup; layout that only changes
/// the look stays in the CSS. One per app. Docs: docs/features/wide-layout.md.
/// </summary>
public sealed class WideScreen(IJSRuntime js) : IDisposable
{
    private DotNetObjectReference<WideScreen>? _reference;

    /// <summary>Raised when <see cref="IsWide"/> changes.</summary>
    public event Action? Changed;

    public bool IsWide { get; private set; }

    /// <summary>
    /// Reads the size now and follows it from then on. Later calls do nothing. A browser without <c>matchMedia</c> is never wide.
    /// </summary>
    public void Start()
    {
        if (_reference is not null)
            return;

        _reference = DotNetObjectReference.Create(this);
        IsWide = ((IJSInProcessRuntime)js).Invoke<bool>("rsipe.wide.subscribe", _reference);
    }

    /// <summary>Called by js/app.js when the window crosses the size.</summary>
    [JSInvokable]
    public void OnChanged(bool wide)
    {
        IsWide = wide;
        Changed?.Invoke();
    }

    public void Dispose() => _reference?.Dispose();
}

using RSipe.Lib.Swaps;

namespace RSipe.Client.Services;

/// <summary>
/// The swaps of the catalogue, one per app, in memory: the recipe page and cooking mode use them to swap the lines a
/// member's food rules avoid, and the "Make it" pages to fill a variation. Loaded once, on the first page that needs them: a
/// page does not wait for them to start, it draws again when they arrive. The swaps are no private data, but they follow the
/// session as the food rules do: no sign-in, no swaps. A failed load leaves no swaps, so no line is swapped, and the next call tries again.
/// </summary>
/// <remarks>The device keeps no copy: offline the food rules are not there either, so there is nothing to swap.</remarks>
public sealed class SwapStore
{
    private int _generation;
    private Task? _loading;

    /// <summary>Raised when the swaps arrive or are set.</summary>
    public event Action? Changed;

    /// <summary>The swaps, by the ingredient they replace and for each in its order. Empty until <see cref="Loaded"/>.</summary>
    public IReadOnlyList<CatalogueSwap> Swaps { get; private set; } = [];

    public bool Loaded { get; private set; }

    /// <summary>Loads the swaps once. A call that is on its way is shared, and a failed one is tried again by the next call.</summary>
    public Task EnsureLoadedAsync(SwapApi api)
    {
        if (Loaded)
            return Task.CompletedTask;

        return _loading is { IsCompleted: false } running ? running : _loading = LoadAsync(api);
    }

    /// <summary>The swaps as the server holds them, after the admin changed them: they replace what was loaded.</summary>
    public void Set(IReadOnlyList<CatalogueSwap> swaps)
    {
        _generation++;
        Swaps = swaps;
        Loaded = true;
        Changed?.Invoke();
    }

    /// <summary>Forgets the swaps, so the next page that needs them loads them again.</summary>
    public void Forget()
    {
        _generation++;
        _loading = null;
        Swaps = [];
        Loaded = false;
        Changed?.Invoke();
    }

    private async Task LoadAsync(SwapApi api)
    {
        var generation = _generation;
        var result = await api.ListAsync();
        if (generation != _generation)
            return;

        if (result.IsOk)
        {
            Set(result.Value!);
        }
    }
}

using RSipe.Lib.Swaps;

namespace RSipe.Client.Services;

/// <summary>
/// The swaps of the catalogue, one per app, in memory: the recipe page and cooking mode use them to swap the lines a
/// member's food rules avoid, and the "Make it" pages to fill a variation. Loaded once per app start, on the first page that
/// needs them: a page does not wait for them to start, it draws again when they arrive. They are catalogue data, so a sign-out
/// does not forget them. A failed load leaves no swaps, so no line is swapped, and sets <see cref="LoadFailed"/>: the page says
/// so, and the next call tries again.
/// </summary>
/// <remarks>The device keeps no copy: offline the food rules are not there either, so there is nothing to swap.</remarks>
public sealed class SwapStore
{
    private int _generation;
    private Task? _loading;

    /// <summary>Raised when the swaps arrive or are set, or when a load fails.</summary>
    public event Action? Changed;

    /// <summary>The swaps, by the ingredient they replace and for each in its order. Empty until <see cref="Loaded"/>.</summary>
    public IReadOnlyList<CatalogueSwap> Swaps { get; private set; } = [];

    public bool Loaded { get; private set; }

    /// <summary>True when the last load ended with any outcome but OK and 401 (also with no answer at all).</summary>
    public bool LoadFailed { get; private set; }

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
        LoadFailed = false;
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
        else if (result.Outcome != ApiOutcome.SignedOut && !LoadFailed)
        {
            LoadFailed = true;
            Changed?.Invoke();
        }
    }
}

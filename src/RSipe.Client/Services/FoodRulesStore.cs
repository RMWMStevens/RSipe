using RSipe.Lib.Food;

namespace RSipe.Client.Services;

/// <summary>
/// The signed-in member's food rules, one per app, in memory only: never in <c>localStorage</c>, because
/// the rules can hold health data (docs/features/food-rules.md). Loaded once per sign-in, on the first
/// page that needs them; a page does not wait for them to start, it draws again when they arrive.
/// </summary>
/// <remarks>
/// <see cref="AccountStore.SignedOutAsync"/> calls <see cref="Forget"/>, as it does for the other data
/// of a member. An answer that was still on its way then is dropped.
/// </remarks>
public sealed class FoodRulesStore
{
    private int _generation;
    private Task? _loading;

    /// <summary>Raised when the rules arrive, are saved, or are forgotten.</summary>
    public event Action? Changed;

    /// <summary>The rules, or <see cref="FoodRules.None"/> until <see cref="Loaded"/>.</summary>
    public FoodRules Rules { get; private set; } = FoodRules.None;

    public bool Loaded { get; private set; }

    /// <summary>Loads the rules once. A failed load is tried again by the next call.</summary>
    public Task EnsureLoadedAsync(AccountApi api)
    {
        if (Loaded)
            return Task.CompletedTask;

        // A call that is still running is shared; one that ended (it failed, or was dropped) is replaced.
        return _loading is { IsCompleted: false } running ? running : _loading = LoadAsync(api);
    }

    /// <summary>The rules as the server saved them.</summary>
    public void Set(FoodRules rules)
    {
        Rules = rules;
        Loaded = true;
        Changed?.Invoke();
    }

    /// <summary>Forgets the rules: after a sign-out, or when the API answers 401.</summary>
    public void Forget()
    {
        _generation++;
        _loading = null;
        Rules = FoodRules.None;
        Loaded = false;
        Changed?.Invoke();
    }

    private async Task LoadAsync(AccountApi api)
    {
        var generation = _generation;
        var result = await api.FoodRulesAsync();
        // Forgotten while the call was on its way: the next member's load has its own task.
        if (generation != _generation)
            return;

        if (result.IsOk)
            Set(result.Value!);
    }
}

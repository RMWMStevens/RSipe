using RSipe.Lib.Food;

namespace RSipe.Client.Services;

/// <summary>
/// The signed-in member's food rules, one per app, in memory only: never in <c>localStorage</c>, because
/// the rules can hold health data (docs/features/food-rules.md). They are the member's own rules and the part of
/// the others eating (<see cref="Checked"/>): the group part is the rules of other people, so it stays in memory too.
/// Loaded once per sign-in, on the first page that needs them; a page does not wait for them to start, it draws
/// again when they arrive.
/// </summary>
/// <remarks>
/// <see cref="AccountStore.SignedOutAsync"/> calls <see cref="Forget"/>, as it does for the other data
/// of a member. An answer that was still on its way then is dropped. A change to a group or its rules calls
/// <see cref="Invalidate"/>, so the next page that needs the rules loads them again. A new pick of who's eating, and a default
/// group the member saves, call <see cref="Forget"/> (<see cref="EatingChoice.Set"/>).
/// </remarks>
public sealed class FoodRulesStore
{
    private int _generation;
    private Task? _loading;
    private readonly HashSet<int> _originalPicked = [];
    private readonly HashSet<int> _swapsOff = [];

    /// <summary>Raised when the rules arrive, are saved, or are forgotten, or when a load fails and sets <see cref="LoadFailed"/>.</summary>
    public event Action? Changed;

    /// <summary>The rules every check uses: the member's own and the part of the others eating. Empty until <see cref="Loaded"/>.</summary>
    public CheckedFoodRules Checked { get; private set; } = CheckedFoodRules.None;

    /// <summary>The member's own rules only. A check reads <see cref="Checked"/>.</summary>
    public FoodRules Mine => Checked.Mine;

    public bool Loaded { get; private set; }

    /// <summary>
    /// True when a load ended with any outcome but OK and 401 (also with no answer at all), and no rules were loaded in this sign-in. Every page
    /// then acts as if the member has no rules, so the recipe page and cooking mode say so (<c>FoodRulesNotice</c>). A good load,
    /// <see cref="Set(CheckedFoodRules)"/> and <see cref="Forget"/> clear it. After <see cref="Invalidate"/> the old rules stay in
    /// use, so a failed reload does not set it.
    /// </summary>
    public bool LoadFailed { get; private set; }

    // True from the first rules of this sign-in until Forget: the rules in use are real, so a failed reload hides nothing.
    private bool _hasRules;

    /// <summary>Loads the rules once. A failed load is tried again by the next call.</summary>
    public Task EnsureLoadedAsync(AccountApi api)
    {
        if (Loaded)
            return Task.CompletedTask;

        // A call that is still running is shared; one that ended (it failed, or was dropped) is replaced.
        return _loading is { IsCompleted: false } running ? running : _loading = LoadAsync(api);
    }

    /// <summary>
    /// Returns whether the member's last pick on this recipe is the original, so the page does not open a fitting
    /// variation on its own again.
    /// </summary>
    public bool PickedOriginal(int recipeId) => _originalPicked.Contains(recipeId);

    /// <summary>Keeps the member's pick of the original of a recipe: "Original" in the picker, or "Show original" on the recipe page.</summary>
    public void PickOriginal(int recipeId) => _originalPicked.Add(recipeId);

    /// <summary>Drops the pick of the original of a recipe: the member picked a variation, or "Show swaps".</summary>
    public void UnpickOriginal(int recipeId) => _originalPicked.Remove(recipeId);

    /// <summary>
    /// Returns whether the member turned the swaps off for a recipe in cooking mode ("Show original" there keeps the variation).
    /// The page still opens the variation that fits the rules; the original pick (<see cref="PickedOriginal"/>) drops that too.
    /// </summary>
    public bool SwapsTurnedOff(int recipeId) => _swapsOff.Contains(recipeId);

    /// <summary>Turns the swaps off for a recipe, keeping its variation.</summary>
    public void TurnSwapsOff(int recipeId) => _swapsOff.Add(recipeId);

    /// <summary>Turns the swaps on again for a recipe.</summary>
    public void TurnSwapsOn(int recipeId) => _swapsOff.Remove(recipeId);

    /// <summary>
    /// The rules as the server holds them. They replace loaded rules when the member opens the food rules page: the picks
    /// of the original are dropped then, because new rules may fit another variation. A load still on its way
    /// is older than these rules, so its answer is dropped.
    /// </summary>
    public void Set(CheckedFoodRules rules)
    {
        _originalPicked.Clear();
        _swapsOff.Clear();
        Apply(rules);
    }

    /// <summary>
    /// The member's own rules as the server saved them: like <see cref="Set(CheckedFoodRules)"/>, with the group part kept.
    /// The group part holds the other people's rules and the group's, never the member's own, so it does not change.
    /// </summary>
    public void SetMine(FoodRules rules) => Set(new CheckedFoodRules(rules, Checked.Group));

    /// <summary>
    /// Marks the rules as old: the group part may have changed (a group's rules or its people).
    /// The rules in use stay until the next load replaces them, so a page does not flash empty.
    /// </summary>
    public void Invalidate()
    {
        _generation++;
        _loading = null;
        Loaded = false;
    }

    private void Apply(CheckedFoodRules rules)
    {
        _generation++;
        Checked = rules;
        Loaded = true;
        _hasRules = true;
        LoadFailed = false;
        Changed?.Invoke();
    }

    /// <summary>Forgets the rules: after a sign-out, or when the API answers 401.</summary>
    public void Forget()
    {
        _generation++;
        _loading = null;
        Checked = CheckedFoodRules.None;
        Loaded = false;
        _hasRules = false;
        LoadFailed = false;
        _originalPicked.Clear();
        _swapsOff.Clear();
        Changed?.Invoke();
    }

    private async Task LoadAsync(AccountApi api)
    {
        var generation = _generation;
        var result = await api.CheckedFoodRulesAsync();
        // Forgotten, or set by the rules page, while the call was on its way: the next member's load has its own task.
        if (generation != _generation)
            return;

        // Any other answer leaves the rules as they are and tries again at the next call. A 401 is not handled here: the page's
        // own call next to this one (the recipe, the list, the catalogue) gets the same 401 and ends the session.
        // The first load keeps a pick of the original made before the rules arrived.
        if (result.IsOk)
        {
            Apply(result.Value!);
        }
        else if (result.Outcome != ApiOutcome.SignedOut && !_hasRules && !LoadFailed)
        {
            LoadFailed = true;
            Changed?.Invoke();
        }
    }
}

using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The search text and filters of the start screen, and the results they gave, so Back from a recipe
/// shows the same results. One per app, in memory only: a new start begins empty, and a sign-out
/// forgets it, because the next member on the device must not see it.
/// </summary>
/// <remarks>
/// It forgets through <see cref="AccountStore.Changed"/>, which every end of a session goes through,
/// so no page has to remember to clear it.
/// </remarks>
public sealed class RecipeSearchState : IDisposable
{
    private readonly AccountStore _account;

    public RecipeSearchState(AccountStore account)
    {
        _account = account;
        _account.Changed += OnAccountChanged;
    }

    public string Text { get; set; } = "";

    public bool Mine { get; set; }

    /// <summary>The cook picked in "whose recipes", with the name the chip shows.</summary>
    public Cook? Cook { get; set; }

    public RecipeTypes Types { get; set; }

    public int? ReadyMax { get; set; }

    public List<IngredientName> With { get; } = [];

    public List<IngredientName> Without { get; } = [];

    /// <summary>True while the filters panel is open.</summary>
    public bool PanelOpen { get; set; }

    /// <summary>What the last search found, or <see langword="null"/> before the first answer.</summary>
    public IReadOnlyList<RecipeSummary>? Results { get; set; }

    /// <summary>True when the last search could not be done.</summary>
    public bool Failed { get; set; }

    /// <summary>The number of the latest search: an answer of an older one is dropped.</summary>
    public int Request { get; private set; }

    public RecipeQuery Query => new(
        Text, Mine, Cook?.Id, Types, ReadyMax, With.Select(i => i.Id).ToArray(), Without.Select(i => i.Id).ToArray());

    /// <summary>Starts a new search: older answers still on their way are dropped.</summary>
    public int NextRequest() => ++Request;

    /// <summary>Removes the search text and every filter, and the results. The panel stays as it is.</summary>
    public void Clear()
    {
        Text = "";
        Mine = false;
        Cook = null;
        Types = RecipeTypes.None;
        ReadyMax = null;
        With.Clear();
        Without.Clear();
        Results = null;
        Failed = false;
        NextRequest();
    }

    /// <summary>Forgets everything, the panel too.</summary>
    public void Forget()
    {
        Clear();
        PanelOpen = false;
    }

    public void Dispose() => _account.Changed -= OnAccountChanged;

    private void OnAccountChanged()
    {
        // Off: the login was switched off, so there is no member any more either.
        if (_account.State is AccountState.SignedOut or AccountState.Off)
            Forget();
    }
}

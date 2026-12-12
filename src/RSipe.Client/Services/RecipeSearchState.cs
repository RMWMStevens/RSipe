using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The search text and filters of the start screen, and the results they gave, so Back from a recipe
/// shows the same results. One per app, in memory only: a new start begins empty, and a sign-out
/// forgets it, because the next member on the device must not see it.
/// </summary>
/// <remarks>
/// <see cref="AccountStore.SignedOutAsync"/> calls <see cref="Forget"/>, as it does for the other data
/// of a member, so no page has to remember to clear it.
/// </remarks>
public sealed class RecipeSearchState
{
    public string Text { get; set; } = "";

    public bool Mine { get; set; }

    /// <summary>The cook picked in "whose recipes", with the name the chip shows.</summary>
    public Cook? Cook { get; set; }

    public RecipeTypes Types { get; set; }

    /// <summary>The "Fits my food rules" switch. Off at each start, like the other filters.</summary>
    public bool Fits { get; set; }

    /// <summary>The longest ready-in time in minutes, or <see langword="null"/> for no longest time.</summary>
    public int? ReadyMax { get; set; }

    /// <summary>The shortest ready-in time in minutes, or <see langword="null"/> for no shortest time.</summary>
    public int? ReadyMin { get; set; }

    public List<IngredientName> With { get; } = [];

    public List<IngredientName> Without { get; } = [];

    /// <summary>True while the filters panel is open.</summary>
    public bool PanelOpen { get; set; }

    /// <summary>True while the search button has the field open. <see cref="SearchShown"/> also counts a kept search text.</summary>
    public bool SearchOpen { get; set; }

    /// <summary>True when the search field shows: it is open, or a search text is kept.</summary>
    public bool SearchShown => SearchOpen || Text.Length > 0;

    /// <summary>What the last search found, or <see langword="null"/> before the first answer.</summary>
    public IReadOnlyList<RecipeSummary>? Results { get; set; }

    /// <summary>True when the last search could not be done.</summary>
    public bool Failed { get; set; }

    /// <summary>The number of the latest search: an answer of an older one is dropped.</summary>
    public int Request { get; private set; }

    public RecipeQuery Query => new(
        Text, Mine, Cook?.Id, Types, ReadyMax, With.Select(i => i.Id).ToArray(), Without.Select(i => i.Id).ToArray(), Fits, ReadyMin);

    /// <summary>Starts a new search: older answers still on their way are dropped.</summary>
    public int NextRequest() => ++Request;

    /// <summary>Removes the search text and every filter, and the results. The panel and the search field stay as they are.</summary>
    public void Clear()
    {
        Text = "";
        Mine = false;
        Cook = null;
        Types = RecipeTypes.None;
        Fits = false;
        ReadyMax = null;
        ReadyMin = null;
        With.Clear();
        Without.Clear();
        Results = null;
        Failed = false;
        NextRequest();
    }

    /// <summary>Forgets everything, the panel and the search field too.</summary>
    public void Forget()
    {
        Clear();
        PanelOpen = false;
        SearchOpen = false;
    }
}

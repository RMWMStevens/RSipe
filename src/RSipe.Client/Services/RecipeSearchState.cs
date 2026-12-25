using RSipe.Lib.Food;
using RSipe.Lib.Ingredients;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The search text and filters of the start screen, and the results they gave, so Back from a recipe
/// shows the same results. One per app, in memory only: a new start begins empty, and a sign-out
/// forgets it, because the next member on the device must not see it. The Find page has its own
/// (<see cref="FindSearchState"/>).
/// </summary>
/// <remarks>
/// <see cref="AccountStore.SignedOutAsync"/> calls <see cref="Forget"/>, as it does for the other data
/// of a member, so no page has to remember to clear it.
/// </remarks>
public class RecipeSearchState
{
    public string Text { get; set; } = "";

    /// <summary>Which recipes the searches start from: the start screen's recipes.</summary>
    public virtual RecipeScope Scope => RecipeScope.Home;

    /// <summary>The cook picked on the Find page, with the name the chip shows.</summary>
    public Cook? Cook { get; set; }

    public RecipeTypes Types { get; set; }

    public RecipeSeasons Seasons { get; set; }

    /// <summary>The "Fits my food rules" switch. Off at each start, like the other filters.</summary>
    public bool Fits { get; set; }

    /// <summary>The longest ready-in time in minutes, or <see langword="null"/> for no longest time.</summary>
    public int? ReadyMax { get; set; }

    /// <summary>The shortest ready-in time in minutes, or <see langword="null"/> for no shortest time.</summary>
    public int? ReadyMin { get; set; }

    public List<IngredientName> With { get; } = [];

    public List<IngredientName> Without { get; } = [];

    /// <summary>The "Status" filter of the start screen: drafts or published recipes only. The Find page lists published ones only and has no such filter.</summary>
    public RecipeStatus Status { get; set; }

    /// <summary>The "Spice at most" filter: the highest level that still matches. None means no filter.</summary>
    public RecipeSpice SpiceMax { get; set; }

    /// <summary>The "Easy or fancy" filter: the one style. None means no filter.</summary>
    public RecipeStyle Style { get; set; }

    /// <summary>The "Rating" filter: the least stars of the average the card shows. Null means no filter.</summary>
    public int? RatingMin { get; set; }

    /// <summary>The "Source" filter: the picked sources. Empty means no filter.</summary>
    public List<SourceKind> Sources { get; } = [];

    /// <summary>The "Diet" filter: vegan, vegetarian or pescatarian (<see cref="DietLevel.Fish"/>). Null means no filter.</summary>
    public DietLevel? Diet { get; set; }

    /// <summary>The "Without allergens" filter: the picked allergens. None means no filter.</summary>
    public Allergens WithoutAllergens { get; set; }

    /// <summary>The "Last cooked" filter: not in 4 weeks, or never. Any means no filter.</summary>
    public LastCooked LastCooked { get; set; }

    /// <summary>The Diet, Without allergens and Leave out filters as guest rules for a recipe opened from a card, or <see langword="null"/> for none.</summary>
    public GuestRules? Guests => new GuestRules(Diet, WithoutAllergens, Without.ToArray()) is { IsEmpty: false } rules ? rules : null;

    /// <summary>True while the search field is open. It stays open after a visit to a recipe (Back), with its text.</summary>
    public bool SearchOpen { get; set; }

    /// <summary>The words the last answer corrected, each typed word normalized and its suggestions as the reader sees them; empty when none or before the first answer.</summary>
    public IReadOnlyList<SearchCorrection> Corrections { get; set; } = [];

    /// <summary>What the last search found, or <see langword="null"/> before the first answer.</summary>
    public IReadOnlyList<RecipeSummary>? Results { get; set; }

    /// <summary>Takes a deleted recipe out of what is kept, so no card shows it before the next answer.</summary>
    public virtual void Remove(int id) => Results = Dropped(Results, id);

    /// <summary>Returns <paramref name="recipes"/> without the recipe, or <see langword="null"/> when there is no list.</summary>
    protected static IReadOnlyList<RecipeSummary>? Dropped(IReadOnlyList<RecipeSummary>? recipes, int id) =>
        recipes is null ? null : [.. recipes.Where(recipe => recipe.Id != id)];

    /// <summary>True when the last search could not be done.</summary>
    public bool Failed { get; set; }

    /// <summary>The number of the latest search: an answer of an older one is dropped.</summary>
    public int Request { get; private set; }

    public RecipeQuery Query => new(
        Text, false, Cook?.Id, Types, ReadyMax, With.Select(i => i.Id).ToArray(), Without.Select(i => i.Id).ToArray(), Fits, ReadyMin, Scope, Status, Seasons,
        SpiceMax, Style, RatingMin, Sources.ToArray(), Diet, WithoutAllergens, LastCooked);

    /// <summary>Starts a new search: older answers still on their way are dropped.</summary>
    public int NextRequest() => ++Request;

    /// <summary>True from a change of the query until the server has answered it or the call has failed.</summary>
    public bool Waiting { get; set; }

    /// <summary>
    /// The number behind the page's title while a search or a filter is on: "…" until the server answers the query, and
    /// after a failed search the number of cards from the device, or none when there are none.
    /// </summary>
    /// <param name="cards">How many recipe cards the page shows.</param>
    public string? TitleCount(int cards) =>
        Failed ? (cards > 0 ? $"{cards}" : null)
        : Waiting || Results is null ? "…"
        : $"{cards}";

    /// <summary>Removes the search text and every filter, and the results. The search field stays as it is.</summary>
    public void Clear()
    {
        Text = "";
        Cook = null;
        Types = RecipeTypes.None;
        Seasons = RecipeSeasons.None;
        Fits = false;
        ReadyMax = null;
        ReadyMin = null;
        Status = RecipeStatus.Any;
        SpiceMax = RecipeSpice.None;
        Style = RecipeStyle.None;
        RatingMin = null;
        Sources.Clear();
        Diet = null;
        WithoutAllergens = Allergens.None;
        LastCooked = LastCooked.Any;
        With.Clear();
        Without.Clear();
        Results = null;
        Failed = false;
        Waiting = false;
        Corrections = [];
        NextRequest();
    }

    /// <summary>Forgets everything, the search field too.</summary>
    public virtual void Forget()
    {
        Clear();
        SearchOpen = false;
    }
}

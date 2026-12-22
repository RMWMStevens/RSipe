using RSipe.Lib.Cooking;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// Cooking mode's kept places, one per recipe, on the device: where the cook is, the ingredients they
/// ticked and the servings. A reload, a restart or a tab that the phone closed comes back to the same
/// screen. Also says which recipe's cooking mode is open, for the timers bar.
/// </summary>
/// <remarks>
/// The places are plain text in <c>localStorage</c> (<c>rsipe.cooking</c>, <see cref="CookingText"/>), read
/// the first time a place is asked for, which is after the first render (docs/fast-start.md, rules 3 and 6).
/// The rules (24 hours, the recipe's version, at most 10 recipes) are in <see cref="CookingPlaces"/>.
/// </remarks>
public sealed class CookingStore(BrowserStorage storage)
{
    private const string StorageKey = "rsipe.cooking";

    /// <summary>
    /// The history entry state of the cooking address that "Start" opens. Cooking mode then
    /// closes by going back to the recipe page, which is the entry before it.
    /// </summary>
    public const string FromRecipePage = "cooking-from-recipe";

    /// <summary>
    /// The history entry state of "All steps", which adds an entry with the cooking address on top of the cook's entry, so the
    /// phone's Back button and the X return to the step. This one sits on a cook's entry that <see cref="FromRecipePage"/> marks.
    /// </summary>
    public const string OverviewFromRecipePage = "cooking-overview-from-recipe";

    /// <summary>The state of the "All steps" entry on a cook's entry that no recipe page is known to be before.</summary>
    public const string OverviewNotFromRecipePage = "cooking-overview";

    private CookingPlaces? _places;

    // The recipe whose cooking mode is open, or null, and the variation it shows (0 is the original).
    private int? _openRecipeId;
    private int _openVariation;

    /// <summary>Raised when cooking mode opens or closes.</summary>
    public event Action? Changed;

    /// <summary>Raised with a step's number when a tap on a timers bar row asks for that step's screen.</summary>
    public event Action<int>? StepRequested;

    private static DateTimeOffset Now => DateTimeOffset.UtcNow;

    /// <summary>The kept place for this version of the recipe and this variation (0 is the original), or <see langword="null"/>.</summary>
    public CookingPlace? Find(int recipeId, int version, int variation) => Load().Find(recipeId, version, Now, variation);

    /// <summary>Opens a recipe at the servings picked on the recipe page, at its kept place if it has one.</summary>
    public void Begin(int recipeId, int version, decimal servings, int variation)
    {
        var places = Load();
        places.Begin(recipeId, version, servings, Now, variation);
        Persist(places);
    }

    /// <summary>Keeps where the cook is in this recipe.</summary>
    public void Save(int recipeId, int version, decimal servings, CookingScreen screen, IReadOnlyList<int> ticked, int variation)
    {
        var places = Load();
        places.Save(new CookingPlace(recipeId, version, Now, servings, screen, ticked, variation));
        Persist(places);
    }

    /// <summary>A recipe made on this device got its id on the server: its kept place goes on under that id.</summary>
    public void Rename(int recipeId, int newId, int newVersion)
    {
        var places = Load();
        if (places.Rename(recipeId, newId, newVersion))
        {
            Persist(places);
        }
    }

    /// <summary>Drops the kept place of one recipe, for "Finish".</summary>
    public void Remove(int recipeId)
    {
        var places = Load();
        places.Remove(recipeId);
        Persist(places);
    }

    /// <summary>
    /// Forgets every kept place, for the end of a session (<c>AccountStore.SignedOutAsync</c>): a place says
    /// which recipe the member cooked, and the next person on the device must not see it.
    /// </summary>
    public void Clear()
    {
        _places = new CookingPlaces([]);
        storage.Set(StorageKey, CookingText.Encode([]));
    }

    /// <summary>Cooking mode of this recipe, as this variation (0 is the original), opened.</summary>
    public void Open(int recipeId, int variation)
    {
        _openRecipeId = recipeId;
        _openVariation = variation;
        Changed?.Invoke();
    }

    /// <summary>Cooking mode closed.</summary>
    public void Close()
    {
        _openRecipeId = null;
        _openVariation = RecipeVariations.Original;
        Changed?.Invoke();
    }

    /// <summary>True when cooking mode is open for this recipe and variation: its steps are the ones the timers key.</summary>
    public bool IsOpen(int recipeId, int variation) => _openRecipeId == recipeId && _openVariation == variation;

    /// <summary>Asks the open cooking mode to show a step.</summary>
    public void ShowStep(int step) => StepRequested?.Invoke(step);

    private void Persist(CookingPlaces places) => storage.Set(StorageKey, CookingText.Encode(places.Places));

    private CookingPlaces Load() => _places ??= new CookingPlaces(CookingText.Decode(storage.Get(StorageKey), Now));
}

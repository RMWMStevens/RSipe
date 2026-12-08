using RSipe.Lib.Cooking;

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

    private CookingPlaces? _places;

    /// <summary>The recipe whose cooking mode is open, or <see langword="null"/>.</summary>
    public int? OpenRecipeId { get; private set; }

    /// <summary>Raised when cooking mode opens or closes.</summary>
    public event Action? Changed;

    public static DateTimeOffset Now => DateTimeOffset.UtcNow;

    /// <summary>The kept place for this version of the recipe, or <see langword="null"/>.</summary>
    public CookingPlace? Find(int recipeId, int version) => Load().Find(recipeId, version, Now);

    /// <summary>
    /// Opens a recipe at the servings picked on the recipe page. With a kept place for this version of the
    /// recipe, the cook keeps the screen and the ticks; the servings are the ones picked now.
    /// </summary>
    public void Begin(int recipeId, int version, int servings)
    {
        var kept = Find(recipeId, version);
        Save(kept is null
            ? new CookingPlace(recipeId, version, Now, servings, CookingScreen.Ingredients, [])
            : kept with { Servings = servings, SavedAt = Now });
    }

    public void Save(CookingPlace place)
    {
        var places = Load();
        places.Save(place with { SavedAt = Now });
        storage.Set(StorageKey, CookingText.Encode(places.Places));
    }

    /// <summary>Drops the kept place of one recipe, for "Finish cooking".</summary>
    public void Remove(int recipeId)
    {
        var places = Load();
        places.Remove(recipeId);
        storage.Set(StorageKey, CookingText.Encode(places.Places));
    }

    /// <summary>
    /// Forgets every kept place, for sign-out and leaving: a place says which recipe the member cooked, and
    /// the next person on the device must not see it.
    /// </summary>
    public void Clear()
    {
        _places = new CookingPlaces([]);
        storage.Set(StorageKey, CookingText.Encode([]));
    }

    /// <summary>Cooking mode of this recipe opened.</summary>
    public void Open(int recipeId)
    {
        OpenRecipeId = recipeId;
        Changed?.Invoke();
    }

    /// <summary>
    /// Cooking mode of this recipe closed. Returns false, and does nothing, when it was not the open one:
    /// another recipe's cooking mode opened since.
    /// </summary>
    public bool Close(int recipeId)
    {
        if (OpenRecipeId != recipeId)
            return false;

        OpenRecipeId = null;
        Changed?.Invoke();
        return true;
    }

    private CookingPlaces Load() => _places ??= new CookingPlaces(CookingText.Decode(storage.Get(StorageKey), Now));
}

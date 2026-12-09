namespace RSipe.Lib.Cooking;

/// <summary>The places the cook keeps, one per recipe, newest first.</summary>
public sealed class CookingPlaces
{
    /// <summary>At most this many recipes keep a place: the oldest go first.</summary>
    public const int Max = 10;

    /// <summary>A place is forgotten after this long without a change: yesterday's place must not come back today.</summary>
    public static readonly TimeSpan KeepFor = TimeSpan.FromHours(24);

    private readonly List<CookingPlace> _places;

    public CookingPlaces(IEnumerable<CookingPlace> places) => _places = [.. places.Take(Max)];

    public IReadOnlyList<CookingPlace> Places => _places;

    /// <summary>
    /// Returns the place for a recipe, or <see langword="null"/> when there is none, when the recipe
    /// changed since (<paramref name="version"/> differs), or when it is older than <see cref="KeepFor"/>.
    /// </summary>
    public CookingPlace? Find(int recipeId, int version, DateTimeOffset now) =>
        _places.Find(place => place.RecipeId == recipeId && place.Version == version && IsFresh(place, now));

    /// <summary>Keeps a place as the newest one, in place of the recipe's earlier one.</summary>
    public void Save(CookingPlace place)
    {
        _places.RemoveAll(other => other.RecipeId == place.RecipeId);
        _places.Insert(0, place);
        if (_places.Count > Max)
            _places.RemoveRange(Max, _places.Count - Max);
    }

    /// <summary>
    /// Keeps and returns the place for a recipe opened at the servings picked now. With a kept place for
    /// this version of the recipe, the cook keeps the screen and the ticks; the servings are the new ones.
    /// </summary>
    public CookingPlace Begin(int recipeId, int version, int servings, DateTimeOffset now)
    {
        var place = Find(recipeId, version, now) is { } kept
            ? kept with { Servings = servings, SavedAt = now }
            : new CookingPlace(recipeId, version, now, servings, CookingScreen.Ingredients, []);
        Save(place);
        return place;
    }

    public void Remove(int recipeId) => _places.RemoveAll(place => place.RecipeId == recipeId);

    /// <summary>True when the place is not older than <see cref="KeepFor"/>.</summary>
    public static bool IsFresh(CookingPlace place, DateTimeOffset now) => now - place.SavedAt <= KeepFor;
}

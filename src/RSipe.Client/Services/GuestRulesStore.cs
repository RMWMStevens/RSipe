using RSipe.Lib.Food;

namespace RSipe.Client.Services;

/// <summary>
/// The guest rules of the recipes the member opened with them, in memory only: from a card while the Diet, Without
/// allergens or Leave out filter is on, or from a week plan meal. A recipe page or cooking mode uses them only when its
/// address says so (<see cref="Marker"/>), so a recipe opened any other way takes nothing. The address says how the recipe
/// was opened, never a rule. See docs/features/guest-rules.md.
/// </summary>
/// <remarks><see cref="AccountStore.SignedOutAsync"/> calls <see cref="Forget"/>.</remarks>
public sealed class GuestRulesStore
{
    private sealed record Entry(GuestRules Rules, GuestRules Stopped);

    private readonly Dictionary<(int Recipe, string Marker), Entry> _recipes = [];

    // How each recipe was last opened, also without guest rules.
    private readonly Dictionary<int, string?> _opened = [];

    /// <summary>What an address says: <c>guests=1</c> (from the filters), <c>meal={id}</c> (from a meal) or <see langword="null"/>.</summary>
    public static string? Marker(string? guests, int? meal) => meal is { } id ? MealMarker(id) : guests == "1" ? FiltersMarker : null;

    /// <summary>The address part of a recipe opened while a guest filter is on.</summary>
    public const string FiltersMarker = "guests=1";

    /// <summary>The address part of a recipe opened from the meal.</summary>
    public static string MealMarker(int meal) => $"meal={meal}";

    /// <summary>Returns <paramref name="address"/>, or a query, with <paramref name="marker"/> in it. The address has no fragment.</summary>
    public static string With(string address, string? marker) =>
        marker is null ? address : address.Contains('?') ? $"{address}&{marker}" : $"{address}?{marker}";

    /// <summary>A card was tapped while the filters give <paramref name="rules"/>: a rule stopped before counts again.</summary>
    public void OpenFromFilters(int recipeId, GuestRules rules) => _recipes[(recipeId, FiltersMarker)] = new(rules, GuestRules.None);

    /// <summary>
    /// Reads the guest rules of the meal for its recipe. A rule stopped on the recipe page stays stopped. Returns false
    /// when the meal could not be read, so nobody knows its rules; a meal that is gone or has none gives true.
    /// </summary>
    public async Task<bool> LoadMealAsync(WeekApi week, int recipeId, int meal)
    {
        var result = await week.MealAsync(meal);
        var key = (recipeId, MealMarker(meal));
        var known = _recipes.GetValueOrDefault(key);
        if (result.Outcome == ApiOutcome.NotFound)
        {
            _recipes.Remove(key);
            return true;
        }

        if (result.Value is not { } read || read.RecipeId != recipeId)
        {
            // The rules read before stay in use.
            return known is not null;
        }

        _recipes[key] = new(read.Guests ?? GuestRules.None, known?.Stopped ?? GuestRules.None);
        return true;
    }

    /// <summary>The rules that count for the recipe opened as <paramref name="marker"/> says, or <see langword="null"/> for none.</summary>
    public GuestRules? RulesOf(int recipeId, string? marker) =>
        marker is not null && _recipes.GetValueOrDefault((recipeId, marker)) is { } entry
        && entry.Rules.Except(entry.Stopped) is { IsEmpty: false } rules
            ? rules
            : null;

    /// <summary>Returns <paramref name="food"/> with the guest rules of the recipe.</summary>
    public CheckedFoodRules CheckedFor(int recipeId, string? marker, CheckedFoodRules food) =>
        RulesOf(recipeId, marker) is { } guests ? food with { Guests = guests, GuestsOfMeal = marker != FiltersMarker } : food;

    /// <summary>Stops the rules in <paramref name="rule"/> for this recipe only; the filter stays on and the meal keeps them.</summary>
    public void Stop(int recipeId, string? marker, GuestRules rule)
    {
        if (marker is not null && _recipes.GetValueOrDefault((recipeId, marker)) is { } entry)
        {
            _recipes[(recipeId, marker)] = entry with { Stopped = entry.Stopped.With(rule) };
        }
    }

    /// <summary>The recipe page or cooking mode shows the recipe as <paramref name="marker"/> says.</summary>
    public void Opened(int recipeId, string? marker) => _opened[recipeId] = marker;

    /// <summary>How the recipe was last opened, for a link that brings the cook back to it.</summary>
    public string? MarkerOf(int recipeId) => _opened.GetValueOrDefault(recipeId);

    /// <summary>A recipe made on this device got its id on the server: what it was opened with goes on under that id.</summary>
    public void Rename(int recipeId, int newId)
    {
        foreach (var key in _recipes.Keys.Where(key => key.Recipe == recipeId).ToArray())
        {
            _recipes.Remove(key, out var entry);
            _recipes[(newId, key.Marker)] = entry!;
        }

        if (_opened.Remove(recipeId, out var marker))
        {
            _opened[newId] = marker;
        }
    }

    /// <summary>Forgets everything: after a sign-out.</summary>
    public void Forget()
    {
        _recipes.Clear();
        _opened.Clear();
    }
}

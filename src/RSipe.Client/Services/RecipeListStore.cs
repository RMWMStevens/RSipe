using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The recipe list the start screen shows: the copy kept on the device until the API answers, then
/// the fresh one. One per app.
/// </summary>
/// <remarks>
/// The copy is plain text in <c>localStorage</c> (<see cref="RecipeListText"/>), so the start screen
/// can read it before its first render without JSON (docs/fast-start.md, rules 3 and 6).
/// </remarks>
public sealed class RecipeListStore(BrowserStorage storage)
{
    private const string StorageKey = "rsipe.recipes";

    private bool _read;

    /// <summary>The last known list, or <see langword="null"/> when none is known.</summary>
    public IReadOnlyList<RecipeSummary>? Recipes { get; private set; }

    /// <summary>True when the last answer said nobody is signed in.</summary>
    public bool SignedOut { get; private set; }

    /// <summary>True once the API answered in this app session.</summary>
    public bool IsFresh { get; private set; }

    /// <summary>
    /// True when the list's food marks, dislike counts and last days eaten are the API's answer for who is eating now:
    /// from that answer until <see cref="DropMarks"/>. The copy on the device holds none of them.
    /// </summary>
    public bool HasMarks { get; private set; }

    /// <summary>Reads the copy kept on the device, once per app session.</summary>
    public void ReadCache()
    {
        if (_read)
            return;

        _read = true;
        var text = storage.Get(StorageKey);
        SignedOut = text == RecipeListText.SignedOut;
        Recipes = RecipeListText.Decode(text);
    }

    public void Update(IReadOnlyList<RecipeSummary> recipes)
    {
        Recipes = recipes;
        SignedOut = false;
        IsFresh = true;
        HasMarks = true;
        storage.Set(StorageKey, RecipeListText.Encode(recipes));
    }

    /// <summary>
    /// Takes the food marks, the dislike counts and the last day eaten off the list: who's eating changed, so they were
    /// worked out for other people. The list itself stays fresh, so the offline copies go on as before.
    /// </summary>
    public void DropMarks()
    {
        HasMarks = false;
        if (Recipes is not null)
        {
            Recipes = [.. Recipes.Select(recipe => recipe with { BreaksRules = false, FitsWithSwaps = false, FitsWithVariation = false, OnlyTooSpicy = false, Dislikes = 0, LastDayEaten = null })];
        }
    }

    /// <summary>
    /// Changes one recipe of the list and keeps the copy on the device, so a pin or an opening shows at once when the
    /// member goes back to the start screen, before the fresh list arrives. Does nothing while no list is known.
    /// </summary>
    public void Change(int id, Func<RecipeSummary, RecipeSummary> change)
    {
        if (Recipes is null)
            return;

        Recipes = [.. Recipes.Select(recipe => recipe.Id == id ? change(recipe) : recipe)];
        storage.Set(StorageKey, RecipeListText.Encode(Recipes));
    }

    /// <summary>
    /// Takes the pin that the server answered for one recipe, so a copy of it shows that pin too (<see cref="RecipeCopies"/>).
    /// Does nothing when the list agrees or does not hold the recipe.
    /// </summary>
    public void SetPinned(int id, bool pinned)
    {
        if (Recipes?.FirstOrDefault(recipe => recipe.Id == id) is { } listed && listed.IsPinned != pinned)
        {
            Change(id, recipe => recipe with { PinnedAt = pinned ? DateTime.UtcNow : null });
        }
    }

    /// <summary>
    /// Adds a recipe to the list when it is not in it, and keeps the copy on the device: another member's recipe the member just
    /// pinned or added, which the start screen then shows at once. Does nothing while no list is known.
    /// </summary>
    public void AddIfMissing(RecipeSummary recipe)
    {
        if (Recipes is null || Recipes.Any(listed => listed.Id == recipe.Id))
            return;

        Recipes = [.. Recipes, recipe];
        storage.Set(StorageKey, RecipeListText.Encode(Recipes));
    }

    /// <summary>
    /// Takes one recipe out of the list and keeps the copy on the device, so a deleted recipe is not on the
    /// start screen before the fresh list arrives. Does nothing while no list is known.
    /// </summary>
    public void Remove(int id)
    {
        if (Recipes is null)
            return;

        Recipes = [.. Recipes.Where(recipe => recipe.Id != id)];
        storage.Set(StorageKey, RecipeListText.Encode(Recipes));
    }

    /// <summary>Forgets the list: the next start shows that sign-in is needed, and no recipes.</summary>
    public void MarkSignedOut()
    {
        Recipes = null;
        SignedOut = true;
        IsFresh = true;
        storage.Set(StorageKey, RecipeListText.SignedOut);
    }
}

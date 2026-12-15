using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// The recipes opened in this app session, so a page shows one at once when the cook comes back to it (Back from cooking mode or
/// from the editor). The page still asks the server and replaces what it shows when the recipe changed (docs/features/loading.md).
/// One per app, like <see cref="RecipeListStore"/>.
/// </summary>
/// <remarks>
/// Only the server's answers go in. A call that changes a recipe drops its entry (<see cref="Drop"/>), and signing out clears all of
/// them (<see cref="Clear"/>). Nothing is kept on the device: a new session starts empty.
/// </remarks>
public sealed class RecipeMemory
{
    /// <summary>How many recipes are kept: enough for a cooking evening. The one used longest ago goes first.</summary>
    public const int Capacity = 20;

    // Oldest use first.
    private readonly List<RecipeDetails> _recipes = [];

    /// <summary>
    /// Counts the drops and clears. A call that starts at one number and ends at another may hold a recipe that changed in
    /// between, so <see cref="Put"/> ignores its answer.
    /// </summary>
    public int Generation { get; private set; }

    /// <summary>Returns the recipe, or <see langword="null"/> when it is not kept.</summary>
    public RecipeDetails? Get(int id)
    {
        var index = _recipes.FindIndex(recipe => recipe.Id == id);
        if (index < 0)
            return null;

        var recipe = _recipes[index];
        _recipes.RemoveAt(index);
        _recipes.Add(recipe);
        return recipe;
    }

    /// <summary>Keeps the server's answer, unless <paramref name="generation"/> is not the current one.</summary>
    public void Put(RecipeDetails recipe, int generation)
    {
        if (generation != Generation)
            return;

        _recipes.RemoveAll(kept => kept.Id == recipe.Id);
        _recipes.Add(recipe);
        if (_recipes.Count > Capacity)
        {
            _recipes.RemoveAt(0);
        }
    }

    /// <summary>Forgets a recipe that was changed or deleted.</summary>
    public void Drop(int id)
    {
        Generation++;
        _recipes.RemoveAll(recipe => recipe.Id == id);
    }

    /// <summary>Forgets every recipe: the member signed out.</summary>
    public void Clear()
    {
        Generation++;
        _recipes.Clear();
    }
}

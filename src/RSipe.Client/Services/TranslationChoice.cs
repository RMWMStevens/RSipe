using RSipe.Client.Components;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// Which recipes the reader switched back to their original text, for this app session. A recipe the API sent a translation for
/// shows translated in the app's language, until the reader taps "Show original"; the pages of one recipe (recipe, cooking mode) share the choice.
/// One per app.
/// </summary>
public sealed class TranslationChoice
{
    private readonly HashSet<int> _original = [];

    /// <summary>Returns the recipe as the reader reads it: the translated copy, or the original after "Show original".</summary>
    public RecipeDetails View(RecipeDetails recipe) =>
        _original.Contains(recipe.Id) ? recipe : recipe.In(RecipeText.Language);

    /// <summary>True when the reader switched <paramref name="recipe"/> to its original text.</summary>
    public bool ShowsOriginal(RecipeDetails recipe) => _original.Contains(recipe.Id);

    /// <summary>Switches the recipe between its translation and its original.</summary>
    public void Toggle(RecipeDetails recipe)
    {
        if (!_original.Add(recipe.Id))
        {
            _original.Remove(recipe.Id);
        }
    }
}

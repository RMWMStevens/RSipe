namespace RSipe.Lib.Recipes;

/// <summary>
/// The language of what a recipe on screen writes from codes: the ingredient names, the units and the numbers. It is the
/// language of the text beside them, so a line never reads half in one language. <paramref name="Recipe"/> is for the
/// recipe's own lines and steps, <paramref name="Variation"/> for those of the picked variation. Both are "nl" or "en".
/// </summary>
public sealed record LineLanguages(string Recipe, string Variation)
{
    /// <summary>
    /// Returns the languages for <paramref name="shown"/> at variation <paramref name="variation"/>. The original (the same
    /// object as <paramref name="source"/>, the recipe as the API sent it) is in the recipe's language, and a contributed
    /// variation in the one its maker wrote it in, else the recipe's. A translated copy, and a recipe or variation with no
    /// language, are in <paramref name="appLanguage"/>.
    /// </summary>
    public static LineLanguages For(RecipeDetails? source, RecipeDetails? shown, int variation, string appLanguage)
    {
        if (source is null || !ReferenceEquals(source, shown))
            return new(appLanguage, appLanguage);

        var recipe = Stored(source.Language) ?? appLanguage;
        var contributed = variation < 0 ? source.ContributedVariations.FirstOrDefault(found => found.Number == variation) : null;
        return new(recipe, Stored(contributed?.Language) ?? recipe);
    }

    /// <summary>
    /// The language of an ingredient line: the variation's for a line it replaces or adds. A line that a catalogue swap
    /// made counts as the recipe's.
    /// </summary>
    public string Of(AppliedLine line) => line.Kind != AppliedLineKind.Base && line.Swap is null ? Variation : Recipe;

    /// <summary>The language of a step's text: the variation's for a step of its own.</summary>
    public string Of(AppliedStep step) => step.OwnStep ? Variation : Recipe;

    private static string? Stored(string? language) => RecipeLanguages.IsValid(language) ? language : null;
}

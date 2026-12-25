using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// The hot ingredients of a recipe, by their English catalogue name, for the editor's question how spicy the recipe is
/// and for the food rules warning about a recipe that is too spicy. No level is suggested: that depends on the amount,
/// so the author picks it.
/// </summary>
public static class SpiceSuggestion
{
    private static readonly string[] HotNames =
    [
        "red chilli",
        "green chilli",
        "chilli flakes",
        "chilli powder",
        "cayenne pepper",
        "sambal oelek",
        "sriracha sauce",
        "jalapeño pepper",
        "hot pepper sauce",
        "red curry paste",
        "green curry paste",
        "yellow curry paste",
    ];

    // The names as TextNormalizer writes them, so a catalogue name with another case or accent still counts.
    private static readonly HashSet<string> Hot = new(HotNames.Select(TextNormalizer.Normalize), StringComparer.Ordinal);

    /// <summary>The English catalogue names that count as hot.</summary>
    public static IEnumerable<string> Names => HotNames;

    /// <summary>
    /// The hot ingredients of <paramref name="ingredients"/>, each once, in the order of the list. A null is a line whose
    /// ingredient is not in the catalogue yet.
    /// </summary>
    public static List<IngredientName> Of(IEnumerable<IngredientName?> ingredients)
    {
        var found = new List<IngredientName>();
        foreach (var ingredient in ingredients)
        {
            if (ingredient?.NameEn is { } name && Hot.Contains(TextNormalizer.Normalize(name)) && !found.Exists(other => other.Id == ingredient.Id))
            {
                found.Add(ingredient);
            }
        }

        return found;
    }
}

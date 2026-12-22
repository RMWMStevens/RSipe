using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// The season that the editor suggests from a recipe's own ingredients. Only a few ingredients that are clearly of one
/// season count, by their English catalogue name; a special day is never suggested.
/// </summary>
public static class SeasonSuggestion
{
    private static readonly Dictionary<string, RecipeSeasons> Seasons = new(StringComparer.Ordinal)
    {
        ["green asparagus"] = RecipeSeasons.Spring,
        ["white asparagus"] = RecipeSeasons.Spring,
        ["rhubarb"] = RecipeSeasons.Spring,
        ["strawberries"] = RecipeSeasons.Summer,
        ["cherries"] = RecipeSeasons.Summer,
        ["pumpkin"] = RecipeSeasons.Autumn,
        ["butternut squash"] = RecipeSeasons.Autumn,
        ["kale"] = RecipeSeasons.Winter,
        ["brussels sprouts"] = RecipeSeasons.Winter,
        ["sauerkraut"] = RecipeSeasons.Winter,
    };

    /// <summary>The English catalogue names that give a suggestion.</summary>
    public static IEnumerable<string> Names => Seasons.Keys;

    /// <summary>
    /// Returns the one season of the listed ingredients in <paramref name="ingredients"/>, and those ingredients, each once.
    /// Returns <see cref="RecipeSeasons.None"/> and no ingredients when none is listed or they are of different seasons.
    /// A null is a line whose ingredient is not in the catalogue yet.
    /// </summary>
    public static (RecipeSeasons Season, IReadOnlyList<IngredientName> From) Of(IEnumerable<IngredientName?> ingredients)
    {
        var season = RecipeSeasons.None;
        var from = new List<IngredientName>();
        foreach (var ingredient in ingredients)
        {
            if (ingredient?.NameEn is not { } name || !Seasons.TryGetValue(TextNormalizer.Normalize(name), out var found))
                continue;

            if (season != RecipeSeasons.None && season != found)
                return (RecipeSeasons.None, []);

            season = found;
            if (!from.Exists(other => other.Id == ingredient.Id))
            {
                from.Add(ingredient);
            }
        }

        return (season, from);
    }
}

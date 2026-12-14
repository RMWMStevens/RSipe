using RSipe.Lib.Recipes;

namespace RSipe.Lib.Translation;

/// <summary>
/// Every text a member writes in or for a recipe, by key. One traversal serves both the list of texts to translate
/// (<see cref="Of"/>) and the swap to the translations (<see cref="Map"/>), so the two never drift apart.
/// </summary>
/// <remarks>
/// Keys: <c>name</c>, <c>description</c>, <c>step:2</c>, <c>line:1:section</c>, <c>line:1:note</c>, and for the author's
/// variation 0 <c>v:0:name</c>, <c>v:0:step:1</c>, <c>v:0:change:2:section</c>, <c>v:0:change:2:note</c>. A contributed
/// variation has the keys of one variation without the <c>v:0:</c> prefix. A key is a position, not an id: a save re-creates
/// the lines, steps and variations. Not translated, as proper names or fixed words: the source's name, brand and link, the
/// author's name, and the ingredient names of the catalogue (both languages exist there).
/// </remarks>
public static class RecipeTexts
{
    /// <summary>Returns the recipe's own texts (not those of the contributed variations) by key.</summary>
    public static Dictionary<string, string> Of(RecipeDetails recipe)
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        Map(recipe, (key, text) =>
        {
            texts[key] = text;
            return null;
        });
        return texts;
    }

    /// <summary>Returns the texts of one variation by key, each key starting with <paramref name="prefix"/>.</summary>
    public static Dictionary<string, string> Of(RecipeVariation variation, string prefix = "")
    {
        var texts = new Dictionary<string, string>(StringComparer.Ordinal);
        Map(variation, prefix, (key, text) =>
        {
            texts[key] = text;
            return null;
        });
        return texts;
    }

    /// <summary>
    /// Returns the recipe with each text that <paramref name="replace"/> answers for replaced. The answer is null to keep a text.
    /// A blank text is not offered. The contributed variations stay as they are: they have their own language.
    /// </summary>
    public static RecipeDetails Map(RecipeDetails recipe, Func<string, string, string?> replace) => recipe with
    {
        Name = Swap("name", recipe.Name, replace) ?? recipe.Name,
        Description = Swap("description", recipe.Description, replace),
        Ingredients = [.. recipe.Ingredients.Select((line, index) => MapLine(line, $"line:{index}:", replace))],
        Steps = [.. recipe.Steps.Select((step, index) => step with { Text = Swap($"step:{index}", step.Text, replace) ?? step.Text })],
        Variations = [.. recipe.Variations.Select((variation, index) => Map(variation, $"v:{index}:", replace))],
    };

    /// <summary>Returns the variation with the texts <paramref name="replace"/> answers for replaced.</summary>
    public static RecipeVariation Map(RecipeVariation variation, string prefix, Func<string, string, string?> replace) => variation with
    {
        Name = Swap($"{prefix}name", variation.Name, replace) ?? variation.Name,
        Changes = [.. variation.Changes.Select((change, index) => change with
        {
            To = change.To is null ? null : MapLine(change.To, $"{prefix}change:{index}:", replace),
        })],
        Steps = [.. variation.Steps.Select((step, index) => step with { Text = Swap($"{prefix}step:{index}", step.Text, replace) ?? step.Text })],
    };

    private static RecipeIngredientLine MapLine(RecipeIngredientLine line, string prefix, Func<string, string, string?> replace) => line with
    {
        Section = Swap($"{prefix}section", line.Section, replace),
        Note = Swap($"{prefix}note", line.Note, replace),
    };

    private static string? Swap(string key, string? text, Func<string, string, string?> replace) =>
        string.IsNullOrWhiteSpace(text) ? text : replace(key, text) ?? text;
}

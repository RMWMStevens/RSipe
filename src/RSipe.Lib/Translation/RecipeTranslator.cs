using RSipe.Lib.Recipes;

namespace RSipe.Lib.Translation;

/// <summary>One stored translation: the fingerprint of the original it was made from, and the translated text.</summary>
public sealed record StoredText(string Hash, string Text);

/// <summary>The stored translations of a recipe or of one contributed variation, by key, with the language of its original.</summary>
/// <param name="Language">The language of the original; null when the recipe has none (then nothing of it is translated).</param>
public sealed record StoredTexts(TextLanguage? Language, IReadOnlyDictionary<string, StoredText> Rows)
{
    public static StoredTexts None { get; } = new(null, new Dictionary<string, StoredText>());

    /// <summary>Returns the stored translation for <paramref name="key"/> when it was made from <paramref name="original"/>, else null.</summary>
    public string? Find(string key, string original) =>
        Rows.TryGetValue(key, out var row) && row.Hash == TextHash.Of(original) ? row.Text : null;
}

/// <summary>Builds the copies of a recipe that readers in the other language see.</summary>
public static class RecipeTranslator
{
    /// <summary>
    /// Returns the Dutch and the English copy of <paramref name="recipe"/>, each null when no text of it is translated into that
    /// language. A text shows translated only while the stored translation was made from the text as it is now. The
    /// recipe's own texts use <paramref name="own"/>; each contributed variation uses its own entry of <paramref name="contributed"/> (by id).
    /// </summary>
    public static RecipeTranslated? Build(RecipeDetails recipe, StoredTexts own, IReadOnlyDictionary<int, StoredTexts> contributed)
    {
        var dutch = View(recipe, own, contributed, TextLanguage.Dutch);
        var english = View(recipe, own, contributed, TextLanguage.English);
        return dutch is null && english is null ? null : new RecipeTranslated(dutch, english);
    }

    private static RecipeDetails? View(RecipeDetails recipe, StoredTexts own, IReadOnlyDictionary<int, StoredTexts> contributed, TextLanguage target)
    {
        var changed = false;
        var view = recipe;
        if (own.Language?.Target() == target)
        {
            view = RecipeTexts.Map(recipe, (key, text) =>
            {
                var translated = own.Find(key, text);
                changed |= translated is not null;
                return translated;
            });
        }

        var variations = new List<ContributedVariation>(recipe.ContributedVariations.Count);
        foreach (var variation in recipe.ContributedVariations)
        {
            if (contributed.TryGetValue(variation.Id, out var stored) && stored.Language?.Target() == target)
            {
                var mapped = RecipeTexts.Map(variation.Variation, "", (key, text) =>
                {
                    var translated = stored.Find(key, text);
                    changed |= translated is not null;
                    return translated;
                });
                variations.Add(variation with { Variation = mapped });
            }
            else
            {
                variations.Add(variation);
            }
        }

        return changed ? view with { ContributedVariations = variations } : null;
    }
}

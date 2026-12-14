using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;
using RSipe.Lib.Translation;

namespace RSipe.App.Translations;

/// <summary>Reads the stored translations of a recipe and builds the copies that readers in the other language see.</summary>
internal static class StoredTranslations
{
    /// <summary>
    /// Returns the translated copies of a published recipe, or null for a draft or when nothing is translated. <paramref name="recipe"/>
    /// holds the language of the texts; the contributed variations must be loaded when <paramref name="details"/> has them.
    /// </summary>
    public static async Task<RecipeTranslated?> BuildAsync(RSipeDbContext database, Recipe recipe, RecipeDetails details, CancellationToken cancellationToken)
    {
        if (recipe.PublishedAt is null)
            return null;

        var rows = await database.TextTranslations.AsNoTracking()
            .Where(t => t.RecipeId == recipe.Id)
            .Select(t => new { t.ContributionId, t.Key, t.SourceHash, t.Text })
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
            return null;

        StoredTexts Of(int? contribution, TextLanguage? language) => new(
            language,
            rows.Where(row => row.ContributionId == contribution).ToDictionary(row => row.Key, row => new StoredText(row.SourceHash, row.Text), StringComparer.Ordinal));

        // A variation made before it had a language takes its recipe's.
        var contributed = recipe.Contributions.ToDictionary(
            contribution => contribution.Id, contribution => Of(contribution.Id, TextLanguages.Parse(contribution.Language ?? recipe.Language)));
        return RecipeTranslator.Build(details, Of(null, TextLanguages.Parse(recipe.Language)), contributed);
    }
}

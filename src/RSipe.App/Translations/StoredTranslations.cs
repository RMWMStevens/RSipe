using Microsoft.EntityFrameworkCore;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Recipes;
using RSipe.Lib.Translation;

namespace RSipe.App.Translations;

/// <summary>Reads the stored translations of a recipe and builds the copies that readers in the other language see.</summary>
internal static class StoredTranslations
{
    // One row as the credit line reads it.
    private sealed record Row(int? ContributionId, string Key, string SourceHash, string Text, int? CorrectedById, DateTime? CorrectedAt);

    /// <summary>
    /// Returns the translated copies of a published recipe, or null for a draft or when nothing is translated. <paramref name="recipe"/>
    /// holds the language of the texts; the contributed variations must be loaded when <paramref name="details"/> has them. Each copy
    /// carries the names of the members who corrected a text that reads in its language, newest first, a member who left as null;
    /// the machine's texts stay out of the read.
    /// </summary>
    public static async Task<RecipeTranslated?> BuildAsync(RSipeDbContext database, Recipe recipe, RecipeDetails details, CancellationToken cancellationToken)
    {
        if (recipe.PublishedAt is null)
            return null;

        var rows = await database.TextTranslations.AsNoTracking()
            .Where(t => t.RecipeId == recipe.Id)
            .Select(t => new Row(t.ContributionId, t.Key, t.SourceHash, t.Text, t.CorrectedById, t.CorrectedAt))
            .ToListAsync(cancellationToken);
        if (rows.Count == 0)
            return null;

        StoredTexts Of(int? contribution, TextLanguage? language) => new(
            language,
            rows.Where(row => row.ContributionId == contribution).ToDictionary(row => row.Key, row => new StoredText(row.SourceHash, row.Text), StringComparer.Ordinal));

        // A variation made before it had a language takes its recipe's.
        var contributed = recipe.Contributions.ToDictionary(
            contribution => contribution.Id, contribution => Of(contribution.Id, TextLanguages.Parse(contribution.Language ?? recipe.Language)));
        var translated = RecipeTranslator.Build(details, Of(null, TextLanguages.Parse(recipe.Language)), contributed);
        if (translated is null)
            return null;
        // Most recipes have no correction: skip the work of the credit.
        if (rows.TrueForAll(row => row.CorrectedById is null))
            return translated;

        // A correction counts only while its text still shows: the original has its fingerprint, in an owner the reader sees.
        var ownTexts = RecipeTexts.Of(details);
        var contributionTexts = details.ContributedVariations.ToDictionary(variation => variation.Id, variation => RecipeTexts.Of(variation.Variation));
        var recipeLanguage = TextLanguages.Parse(recipe.Language);
        TextLanguage? LanguageOf(int? contribution) => contribution is null
            ? recipeLanguage
            : recipe.Contributions.Where(c => c.Id == contribution).Select(c => TextLanguages.Parse(c.Language ?? recipe.Language)).FirstOrDefault();
        bool Shows(Row row) => row.ContributionId is null
            ? ownTexts.TryGetValue(row.Key, out var own) && TextHash.Of(own) == row.SourceHash
            : contributionTexts.TryGetValue(row.ContributionId.Value, out var texts) && texts.TryGetValue(row.Key, out var text) && TextHash.Of(text) == row.SourceHash;

        var corrected = rows.Where(row => row.CorrectedById is not null && Shows(row)).ToList();
        var names = await NamesOfAsync(database, corrected.Select(row => row.CorrectedById!.Value).Distinct().ToList(), cancellationToken);

        string?[] CreditFor(TextLanguage target) => corrected
            .Where(row => LanguageOf(row.ContributionId)?.Target() == target)
            .GroupBy(row => row.CorrectedById!.Value)
            .OrderByDescending(group => group.Max(row => row.CorrectedAt))
            .Select(group => names.GetValueOrDefault(group.Key))
            .ToArray();

        return translated with { DutchImprovedBy = CreditFor(TextLanguage.Dutch), EnglishImprovedBy = CreditFor(TextLanguage.English) };
    }

    /// <summary>Returns the name of each member in <paramref name="ids"/>; null for a member who left.</summary>
    public static async Task<Dictionary<int, string?>> NamesOfAsync(RSipeDbContext database, List<int> ids, CancellationToken cancellationToken) =>
        ids.Count == 0
            ? []
            : await database.Users.AsNoTracking().Where(user => ids.Contains(user.Id))
                .ToDictionaryAsync(user => user.Id, user => user.DisplayName.Length == 0 ? null : user.DisplayName, cancellationToken);
}

using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.DAL.Seed;

/// <summary>
/// A row of the short-names seed file: the ingredient's English and Dutch name (the Dutch one is for the person who
/// reads the file) and the short words, both languages together.
/// </summary>
public sealed record ShortNamesSeedRow(string NameEn, string? NameNl, IReadOnlyList<string> ShortNames)
{
    public string NameEnNormalized => TextNormalizer.Normalize(NameEn);

    /// <summary>The words as <c>Ingredients.ShortNames</c> stores them.</summary>
    public string Stored => string.Join(IngredientName.ShortNamesSeparator, ShortNames);
}

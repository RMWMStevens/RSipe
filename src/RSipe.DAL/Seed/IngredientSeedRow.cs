using RSipe.Lib.Ingredients;
using RSipe.Lib.Text;

namespace RSipe.DAL.Seed;

/// <summary>A row of an ingredient seed file, with its labels read.</summary>
public sealed record IngredientSeedRow(
    string NameNl,
    string? PluralNl,
    string NameEn,
    string? PluralEn,
    DietLevel Diet,
    Allergens Allergens,
    SupermarketSection Section,
    bool IsStaple)
{
    public string NameNlNormalized => TextNormalizer.Normalize(NameNl);

    public string NameEnNormalized => TextNormalizer.Normalize(NameEn);
}

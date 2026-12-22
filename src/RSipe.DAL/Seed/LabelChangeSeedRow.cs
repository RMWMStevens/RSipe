using RSipe.Lib.Ingredients;
using RSipe.Lib.Text;

namespace RSipe.DAL.Seed;

/// <summary>A row of a label-changes seed file: the ingredient's English name, its new diet and allergens, and why.</summary>
public sealed record LabelChangeSeedRow(string NameEn, DietLevel Diet, Allergens Allergens, string Reason)
{
    public string NameEnNormalized => TextNormalizer.Normalize(NameEn);
}

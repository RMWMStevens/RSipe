using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.DAL.Seed;

/// <summary>A row of the pack-size seed file: the ingredient's English name, the pack and where the number comes from.</summary>
public sealed record PackSizeSeedRow(string NameEn, int Pack, Unit Unit, string Source)
{
    public string NameEnNormalized => TextNormalizer.Normalize(NameEn);
}

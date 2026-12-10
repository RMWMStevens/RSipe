using RSipe.Lib.Text;

namespace RSipe.DAL.Seed;

/// <summary>A row of the grams-per-cup seed file: the ingredient's English name, the grams and where the number comes from.</summary>
public sealed record GramsPerCupSeedRow(string NameEn, int Grams, string Source)
{
    public string NameEnNormalized => TextNormalizer.Normalize(NameEn);
}

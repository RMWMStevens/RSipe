using RSipe.Lib.Text;

namespace RSipe.DAL.Seed;

/// <summary>A row of the grams-per-piece file: the ingredient's English name, the grams of one piece, how sure the estimate is, and what it rests on.</summary>
public sealed record GramsPerPieceSeedRow(string NameEn, decimal Grams, string Confidence, string Source)
{
    public string NameEnNormalized => TextNormalizer.Normalize(NameEn);
}

using RSipe.Lib.Text;

namespace RSipe.DAL.Seed;

/// <summary>A row of the NEVO link file: the ingredient's English name, its NEVO code (none when left out), how sure the match is, and why.</summary>
public sealed record NevoLinkSeedRow(string NameEn, int? Code, string Confidence, string Note)
{
    public string NameEnNormalized => TextNormalizer.Normalize(NameEn);
}

using RSipe.Lib.Text;

namespace RSipe.DAL.Seed;

/// <summary>A row of the days-fresh seed file: the ingredient's English name, the days and where the number comes from.</summary>
public sealed record DaysFreshSeedRow(string NameEn, int Days, string Source)
{
    public string NameEnNormalized => TextNormalizer.Normalize(NameEn);
}

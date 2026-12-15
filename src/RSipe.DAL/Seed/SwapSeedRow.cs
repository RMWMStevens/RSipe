using RSipe.Lib.Recipes;
using RSipe.Lib.Text;

namespace RSipe.DAL.Seed;

/// <summary>
/// A row of the swaps seed file. The two ingredients are named by their English name. <paramref name="Position"/> is the
/// row's place among the rows of the same <paramref name="FromEn"/>, from 0.
/// </summary>
public sealed record SwapSeedRow(string FromEn, string ToEn, decimal Factor, Unit? Unit, string? TipEn, string? TipNl, int Position)
{
    public string FromEnNormalized => TextNormalizer.Normalize(FromEn);

    public string ToEnNormalized => TextNormalizer.Normalize(ToEn);
}

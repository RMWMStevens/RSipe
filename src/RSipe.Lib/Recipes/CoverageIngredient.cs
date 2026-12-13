using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// An ingredient of a recipe, for the coverage check: the names a step can use for it, and a key that
/// is the same for every line of that ingredient. <see cref="Of"/> keys a catalogue ingredient by its
/// id, <see cref="New"/> an ingredient that is not in the catalogue yet by its normalized name.
/// </summary>
/// <param name="Key">The same for every line of the ingredient.</param>
/// <param name="Names">The names a step can use for it: its names and plurals.</param>
/// <param name="ShortNames">
/// The shorter words cooks write for it ("boter" for "roomboter"), or <c>null</c> for none. A name of
/// another ingredient that is the same words beats a short word (see <see cref="IngredientMentions"/>).
/// </param>
public sealed record CoverageIngredient(string Key, IReadOnlyList<string> Names, IReadOnlyList<string>? ShortNames = null)
{
    /// <summary>A catalogue ingredient: its name and plural in both languages, and its short words.</summary>
    public static CoverageIngredient Of(IngredientName ingredient) =>
        new($"#{ingredient.Id}",
            Present(ingredient.NameNl, ingredient.PluralNl, ingredient.NameEn, ingredient.PluralEn),
            (ingredient.ShortNames ?? "").Split(IngredientName.ShortNamesSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries));

    /// <summary>An ingredient the author typed, that is not in the catalogue yet.</summary>
    public static CoverageIngredient New(string name) =>
        new($"n:{TextNormalizer.Normalize(name)}", Present(name));

    /// <summary>Returns this ingredient with the names and short words of <paramref name="other"/> added.</summary>
    public CoverageIngredient WithNamesOf(CoverageIngredient other) =>
        this with
        {
            Names = [.. Names.Concat(other.Names).Distinct(StringComparer.Ordinal)],
            ShortNames = [.. (ShortNames ?? []).Concat(other.ShortNames ?? []).Distinct(StringComparer.Ordinal)],
        };

    private static string[] Present(params string?[] names) =>
        [.. names.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name!)];
}

using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// An ingredient of a recipe, for the coverage check: the names a step can use for it, and a key that
/// is the same for every line of that ingredient. <see cref="Of"/> keys a catalogue ingredient by its
/// id, <see cref="New"/> an ingredient that is not in the catalogue yet by its normalized name.
/// </summary>
public sealed record CoverageIngredient(string Key, IReadOnlyList<string> Names)
{
    /// <summary>A catalogue ingredient: its name and plural in both languages.</summary>
    public static CoverageIngredient Of(IngredientName ingredient) =>
        new($"#{ingredient.Id}", Present(ingredient.NameNl, ingredient.PluralNl, ingredient.NameEn, ingredient.PluralEn));

    /// <summary>An ingredient the author typed, that is not in the catalogue yet.</summary>
    public static CoverageIngredient New(string name) =>
        new($"n:{TextNormalizer.Normalize(name)}", Present(name));

    private static string[] Present(params string?[] names) =>
        [.. names.Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name!)];
}

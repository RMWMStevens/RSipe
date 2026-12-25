using System.Text.Json.Serialization;
using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Recipes;

/// <summary>
/// An ingredient of the catalogue, with its names in both languages and the strictest diet it fits
/// (<c>null</c> when that is not known, as for an ingredient typed in a recipe), and its allergens
/// (<c>null</c> when they are not known; <see cref="Ingredients.Allergens.None"/> when it has none).
/// <paramref name="ShortNames"/> holds the shorter words cooks write for it, in both languages, separated by
/// <see cref="ShortNamesSeparator"/> ("boter" for roomboter), or <c>null</c> for none. It is one string, so two
/// copies of an ingredient are equal by value. <paramref name="Nutrition"/> holds the values for the nutrition block
/// (<c>null</c> for an ingredient with no NEVO food linked, and in the catalogue list, which has no use for them).
/// <paramref name="Pack"/> is the size of the pack it is sold in (<c>null</c> for one that is not), for the At home
/// list, which fills a new item's pack size from it.
/// </summary>
public sealed record IngredientName(
    int Id, string? NameNl, string? PluralNl, string? NameEn, string? PluralEn, DietLevel? Diet = null, Allergens? Allergens = null, string? ShortNames = null,
    IngredientNutrition? Nutrition = null, PackSize? Pack = null)
{
    /// <summary>The character between the words of <see cref="ShortNames"/>.</summary>
    public const char ShortNamesSeparator = ';';

    /// <summary>The words of <see cref="ShortNames"/>, trimmed; empty for none. Not in the JSON.</summary>
    [JsonIgnore]
    public IReadOnlyList<string> ShortWords =>
        (ShortNames ?? "").Split(ShortNamesSeparator, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
}

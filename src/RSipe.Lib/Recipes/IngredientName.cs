using RSipe.Lib.Ingredients;

namespace RSipe.Lib.Recipes;

/// <summary>
/// An ingredient of the catalogue, with its names in both languages and the strictest diet it fits
/// (<c>null</c> when that is not known, as for an ingredient typed in a recipe).
/// </summary>
public sealed record IngredientName(int Id, string? NameNl, string? PluralNl, string? NameEn, string? PluralEn, DietLevel? Diet = null);

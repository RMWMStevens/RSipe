namespace RSipe.Lib.Recipes;

/// <summary>An ingredient of the catalogue, with its names in both languages.</summary>
public sealed record IngredientName(int Id, string? NameNl, string? PluralNl, string? NameEn, string? PluralEn);

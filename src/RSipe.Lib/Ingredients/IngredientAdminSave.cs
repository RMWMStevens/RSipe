namespace RSipe.Lib.Ingredients;

/// <summary>
/// What the admin sends to add or change an ingredient. An empty name or plural is none. A diet and allergens come
/// together: both set make the ingredient checked. Both empty are allowed only for an unchecked ingredient, which stays
/// unchecked (an add needs both).
/// <paramref name="NevoCode"/> links a NEVO food and <paramref name="GramsPerPiece"/> sets the weight of one piece. A save
/// states the whole ingredient, so an empty value clears the link or the weight.
/// </summary>
public sealed record IngredientAdminSave(
    string? NameNl,
    string? PluralNl,
    string? NameEn,
    string? PluralEn,
    DietLevel? Diet,
    Allergens? Allergens,
    int? NevoCode = null,
    decimal? GramsPerPiece = null);

namespace RSipe.Lib.Ingredients;

/// <summary>
/// What the admin sends to add or change an ingredient. An empty name or plural is none. A diet and allergens come
/// together: both set make the ingredient checked, both empty leave it unchecked (an add needs both).
/// </summary>
public sealed record IngredientAdminSave(
    string? NameNl,
    string? PluralNl,
    string? NameEn,
    string? PluralEn,
    DietLevel? Diet,
    Allergens? Allergens);

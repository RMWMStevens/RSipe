namespace RSipe.Lib.Ingredients;

/// <summary>
/// One ingredient as the admin page lists it: both names and plurals, the labels (empty while unknown), how many recipes use it
/// and whether the translation service made one of its names (<see cref="MachineNameLanguage"/>: <c>nl</c> or <c>en</c>).
/// <see cref="Nevo"/> is the NEVO food whose values stand for the ingredient, and <see cref="GramsPerPiece"/> the weight of one
/// piece; both are empty while unknown.
/// </summary>
public sealed record AdminIngredient(
    int Id,
    string? NameNl,
    string? PluralNl,
    string? NameEn,
    string? PluralEn,
    DietLevel? Diet,
    Allergens? Allergens,
    bool IsChecked,
    string? MachineNameLanguage,
    int Recipes,
    NevoFoodInfo? Nevo = null,
    decimal? GramsPerPiece = null);

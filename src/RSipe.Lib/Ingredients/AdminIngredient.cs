namespace RSipe.Lib.Ingredients;

/// <summary>
/// One ingredient as the admin page lists it: both names and plurals, the labels (empty while unknown), how many recipes use it
/// and whether the translation service made one of its names (<see cref="MachineNameLanguage"/>: <c>nl</c> or <c>en</c>).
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
    int Recipes);

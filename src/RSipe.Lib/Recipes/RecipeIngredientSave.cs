namespace RSipe.Lib.Recipes;

/// <summary>
/// An ingredient line in a save: a catalogue ingredient by <see cref="IngredientId"/>, or a new one by
/// <see cref="NewIngredientName"/> in <see cref="NewIngredientLanguage"/> ("nl" or "en"). The server
/// reuses a catalogue ingredient with the same normalized name in either language.
/// </summary>
public sealed record RecipeIngredientSave(
    decimal? Amount,
    Unit Unit,
    int? IngredientId,
    string? NewIngredientName,
    string? NewIngredientLanguage,
    string? Section,
    string? Note,
    bool DontScale);

namespace RSipe.Lib.Recipes;

/// <summary>
/// The body of a create or a save: the whole recipe. <see cref="Version"/> is the version the editor
/// started from; a create ignores it. <see cref="Variations"/> is the recipe's whole list of variations,
/// in the author's order. A save of a recipe that has variations must send it: without it (a client from
/// before variations existed) the server refuses the save, so it can't drop them. <see cref="Language"/> is the language
/// the recipe is written in, <c>nl</c> or <c>en</c>. A save without it keeps the stored one. A new ingredient then
/// takes the stored language, or the language its own line names when the recipe has none. <see cref="SourceBarcode"/> is the barcode
/// of a product recipe's box, in any form <c>Barcode.TryNormalize</c> reads; the server keeps its stored form, and no barcode for another source. A save without it keeps the stored barcode (a client from before the scan), and an empty one removes it.
/// <see cref="CreateKey"/> is made by the device for a new recipe: a create that is sent again with the same key makes no
/// second recipe. A save ignores it. A save without <see cref="Seasons"/> keeps the stored ones (a client from before
/// the field), and <see cref="RecipeSeasons.None"/> removes them. The same holds for <see cref="Style"/> and <see cref="Spice"/>:
/// a save without them keeps the stored ones, and <see cref="RecipeStyle.None"/> or <see cref="RecipeSpice.None"/> removes one.
/// <see cref="BasedOn"/> is the id of the recipe a copy is made from: only a
/// create reads it, and drops an id that is no published recipe of another member.
/// </summary>
public sealed record RecipeSave(
    string Name,
    string? Description,
    RecipeTypes Types,
    int YieldAmount,
    YieldUnit YieldUnit,
    int? ReadyInMinutes,
    StepLayout StepLayout,
    SourceKind SourceKind,
    string? SourceName,
    string? SourceBrand,
    string? SourceLink,
    int Version,
    IReadOnlyList<RecipeIngredientSave> Ingredients,
    IReadOnlyList<RecipeStep> Steps,
    IReadOnlyList<RecipeVariationSave>? Variations = null,
    string? Language = null,
    string? SourceBarcode = null,
    Guid? CreateKey = null,
    RecipeSeasons? Seasons = null,
    int? BasedOn = null,
    RecipeStyle? Style = null,
    RecipeSpice? Spice = null);

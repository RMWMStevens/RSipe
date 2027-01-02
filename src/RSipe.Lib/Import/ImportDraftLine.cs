using RSipe.Lib.Recipes;

namespace RSipe.Lib.Import;

/// <summary>An ingredient line of a draft, with the amount as a number.</summary>
/// <param name="Uk">The UK value of a line read with a US pint, quart, gallon or fluid ounce, shown under the mark to check; never saved.</param>
/// <param name="SourceText">The recipe's own words when the AI picked the ingredient, shown until the author saves the line; never saved.</param>
public sealed record ImportDraftLine(
    decimal? Amount, Unit Unit, IngredientName? Ingredient, string NewName, string? Section, string Note, bool ToCheck, UkValue? Uk = null,
    string? SourceText = null);

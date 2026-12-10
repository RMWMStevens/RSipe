using RSipe.Lib.Recipes;

namespace RSipe.Lib.Import;

/// <summary>An ingredient line of a draft, with the amount as a number.</summary>
public sealed record ImportDraftLine(
    decimal? Amount, Unit Unit, IngredientName? Ingredient, string NewName, string? Section, string Note, bool ToCheck);

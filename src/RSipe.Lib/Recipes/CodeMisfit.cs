namespace RSipe.Lib.Recipes;

/// <summary>An ingredient of a variation's result that does not fit the variation's code by the catalogue, or has no label to tell.</summary>
public sealed record CodeMisfit(IngredientName Ingredient, bool NoLabel);

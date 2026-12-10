namespace RSipe.Lib.Recipes;

/// <summary>An ingredient line as a contributed variation saw it: the ingredient, the amount and the unit.</summary>
public readonly record struct BaseLineCopy(int IngredientId, decimal? Amount, Unit Unit);

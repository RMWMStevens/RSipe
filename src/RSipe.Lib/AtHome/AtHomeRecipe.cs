using RSipe.Lib.Recipes;

namespace RSipe.Lib.AtHome;

/// <summary>A published recipe that uses something on the At home list, and the ingredients of the list it uses.</summary>
public sealed record AtHomeRecipe(RecipeSummary Recipe, IngredientName[] Uses);

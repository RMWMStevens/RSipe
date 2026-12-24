namespace RSipe.Lib.Recipes;

/// <summary>How spicy a recipe is, picked by its author. <see cref="None"/> means not picked.</summary>
/// <remarks>
/// The database stores it as a number, so a value keeps its number for good: add new ones at the end.
/// The values rise with the heat, so a "spice at most" filter matches the picked level and the ones below it.
/// </remarks>
public enum RecipeSpice
{
    None = 0,
    NotSpicy = 1,
    Mild = 2,
    Medium = 3,
    Hot = 4,
}

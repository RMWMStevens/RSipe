namespace RSipe.Lib.Recipes;

/// <summary>How much work a recipe is, picked by its author. <see cref="None"/> means not picked.</summary>
/// <remarks>The database stores it as a number, so a value keeps its number for good: add new ones at the end.</remarks>
public enum RecipeStyle
{
    None = 0,
    Easy = 1,
    Fancy = 2,
}

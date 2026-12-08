namespace RSipe.Lib.Recipes;

/// <summary>What the yield of a recipe counts, and so what scaling counts.</summary>
/// <remarks>The database stores it as a number, so a value keeps its number for good: add new ones at the end.</remarks>
public enum YieldUnit
{
    People = 0,
    Pieces = 1,
    Tins = 2,
}

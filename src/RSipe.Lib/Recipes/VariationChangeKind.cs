namespace RSipe.Lib.Recipes;

/// <summary>What a variation does with an ingredient: swap a line for another, drop a line, or add one.</summary>
/// <remarks>The database stores it as a number, so a value keeps its number for good: add new ones at the end.</remarks>
public enum VariationChangeKind
{
    Replace = 0,
    LeaveOut = 1,
    Add = 2,
}

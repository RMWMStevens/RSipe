namespace RSipe.Lib.Recipes;

/// <summary>Where a recipe comes from.</summary>
/// <remarks>The database stores it as a number, so a value keeps its number for good: add new ones at the end.</remarks>
public enum SourceKind
{
    Own = 0,
    Website = 1,
    Product = 2,
    /// <summary>Not used: a copy keeps the original's source, and its "Based on" line holds what it was made from. The number stays reserved.</summary>
    Copied = 3,
}

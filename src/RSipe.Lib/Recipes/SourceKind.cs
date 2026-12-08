namespace RSipe.Lib.Recipes;

/// <summary>Where a recipe comes from.</summary>
/// <remarks>The database stores it as a number, so a value keeps its number for good: add new ones at the end.</remarks>
public enum SourceKind
{
    Own = 0,
    Website = 1,
    Product = 2,
    /// <summary>Copied from another RSipe recipe. Only the copy feature sets it; the editor does not offer it.</summary>
    Copied = 3,
}

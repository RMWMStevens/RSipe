namespace RSipe.Lib.Recipes;

/// <summary>The unit of an ingredient line. Metric only, as the plan says.</summary>
/// <remarks>The database stores it as a number, so a value keeps its number for good: add new ones at the end.</remarks>
public enum Unit
{
    None = 0,
    Gram = 1,
    Kilogram = 2,
    Millilitre = 3,
    Litre = 4,
    Tablespoon = 5,
    Teaspoon = 6,
    Piece = 7,
    Pinch = 8,
}

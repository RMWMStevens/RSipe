namespace RSipe.Lib.Recipes;

/// <summary>
/// What a variation is for, from a fixed list. Each code has an icon and a colour on screen, next to the
/// variation's name, so the colour never carries the meaning alone.
/// </summary>
/// <remarks>The database stores it as a number, so a value keeps its number for good: add new ones at the end.</remarks>
public enum VariationCode
{
    /// <summary>A variation that fits no other code.</summary>
    Other = 0,
    Vegan = 1,
    Vegetarian = 2,
    Spicy = 3,
    GlutenFree = 4,
    DairyFree = 5,
}

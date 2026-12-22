namespace RSipe.Lib.Recipes;

/// <summary>
/// The seasons and special days a recipe fits; a recipe has none, one or more. The order is the order the screens show
/// them in.
/// </summary>
/// <remarks>The database stores the flags as one number, so a value keeps its bit for good.</remarks>
[Flags]
public enum RecipeSeasons
{
    None = 0,
    Spring = 1,
    Summer = 2,
    Autumn = 4,
    Winter = 8,
    Easter = 16,
    Sinterklaas = 32,
    Christmas = 64,
    NewYearsEve = 128,
}

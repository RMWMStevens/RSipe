namespace RSipe.Lib.Recipes;

/// <summary>
/// The types of a recipe; a recipe has one or more. The order is how common each type is, most
/// common first: the editor shows them in this order, and the list and the recipe page too.
/// </summary>
/// <remarks>The database stores the flags as one number, so a value keeps its bit for good.</remarks>
[Flags]
public enum RecipeTypes
{
    None = 0,
    Dinner = 1,
    Lunch = 2,
    Breakfast = 4,
    Dessert = 8,
    Baking = 16,
    Side = 32,
    Snack = 64,
    Basics = 128,
    Drink = 256,
}

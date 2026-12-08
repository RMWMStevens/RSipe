namespace RSipe.Lib.Recipes;

// The database stores these as numbers, so a value keeps its number for good: add new ones at the end.

/// <summary>
/// The types of a recipe; a recipe has one or more. The order is how common each type is, most
/// common first: the editor shows them in this order, and the list and the recipe page too.
/// </summary>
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

/// <summary>The unit of an ingredient line. Metric only, as the plan says.</summary>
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

/// <summary>What the yield of a recipe counts, and so what scaling counts.</summary>
public enum YieldUnit
{
    People = 0,
    Pieces = 1,
    Tins = 2,
}

/// <summary>How the steps show: prep first in two lists, or prep while cooking in one list.</summary>
public enum StepLayout
{
    PrepFirst = 0,
    OneList = 1,
}

/// <summary>Where a recipe comes from.</summary>
public enum SourceKind
{
    Own = 0,
    Website = 1,
    Product = 2,
    /// <summary>Copied from another RSipe recipe. Only the copy feature sets it; the editor does not offer it.</summary>
    Copied = 3,
}

public static class RecipeTypeOrder
{
    /// <summary>Every type, most common first.</summary>
    public static readonly IReadOnlyList<RecipeTypes> All =
    [
        RecipeTypes.Dinner, RecipeTypes.Lunch, RecipeTypes.Breakfast, RecipeTypes.Dessert, RecipeTypes.Baking,
        RecipeTypes.Side, RecipeTypes.Snack, RecipeTypes.Basics, RecipeTypes.Drink,
    ];

    /// <summary>Every defined type together: a value with any other bit is not a valid set of types.</summary>
    public const RecipeTypes Defined = RecipeTypes.Dinner | RecipeTypes.Lunch | RecipeTypes.Breakfast | RecipeTypes.Dessert |
        RecipeTypes.Baking | RecipeTypes.Side | RecipeTypes.Snack | RecipeTypes.Basics | RecipeTypes.Drink;

    /// <summary>Returns the types in <paramref name="types"/>, most common first.</summary>
    public static IEnumerable<RecipeTypes> Split(RecipeTypes types) => All.Where(type => types.HasFlag(type));
}

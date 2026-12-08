namespace RSipe.Lib.Recipes;

/// <summary>The recipe types in the order the screens show them, most common first.</summary>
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

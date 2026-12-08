namespace RSipe.Lib.Ingredients;

/// <summary>
/// The strictest diet an ingredient fits. A recipe is as strict as its least strict ingredient.
/// </summary>
/// <remarks>The database stores it as a number, so a value keeps its number for good: add new ones at the end.</remarks>
public enum DietLevel
{
    Vegan = 1,
    Vegetarian = 2,
    Fish = 3,
    Meat = 4,
}

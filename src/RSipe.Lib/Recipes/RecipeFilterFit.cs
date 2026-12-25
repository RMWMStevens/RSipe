namespace RSipe.Lib.Recipes;

/// <summary>What a recipe needs to keep to the Diet and Without allergens filters of the list.</summary>
/// <remarks>The list sends it as a number, so a value keeps its number for good: add new ones at the end.</remarks>
public enum RecipeFilterFit
{
    /// <summary>It keeps to them as written, or no such filter is on.</summary>
    None = 0,

    /// <summary>It keeps to them with swaps.</summary>
    Swaps = 1,

    /// <summary>It keeps to them in the variation that opens for them, with swaps on top when needed.</summary>
    Variation = 2,
}

using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.Client.Services;

/// <summary>
/// The recipe as the recipe page and cooking mode show it: the variation, with the catalogue swaps for the member's
/// merged food rules on top (<see cref="RecipeSwaps"/>). They swap nothing until both the rules and the swaps have arrived,
/// and not when the member turned them off (<see cref="IsOff"/>: the original picked, or cooking mode's "Show original").
/// </summary>
public static class SwapView
{
    /// <summary>Returns the recipe as variation number <paramref name="variation"/> reads it, swapped when the member's rules ask for it.</summary>
    public static AppliedRecipe Apply(RecipeDetails recipe, int variation, FoodRulesStore food, SwapStore swaps, string language) =>
        food.Loaded && swaps.Loaded && !IsOff(recipe.Id, food)
            ? RecipeSwaps.Apply(recipe, variation, food.Checked.Merged, swaps.Swaps, language)
            : RecipeVariations.Apply(recipe, variation, language);

    /// <summary>Returns whether the member turned the swaps off for the recipe: it is shown as written, or cooking mode dropped the swaps.</summary>
    public static bool IsOff(int recipeId, FoodRulesStore food) => food.PickedOriginal(recipeId) || food.SwapsTurnedOff(recipeId);

    /// <summary>Returns whether the member's rules would swap a line of the recipe as variation <paramref name="variation"/> reads it: the page offers "Show swaps" when they are off.</summary>
    public static bool WouldSwap(RecipeDetails recipe, int variation, FoodRulesStore food, SwapStore swaps, string language) =>
        food.Loaded && swaps.Loaded && RecipeSwaps.Apply(recipe, variation, food.Checked.Merged, swaps.Swaps, language).SwapsMade.Count > 0;
}

using RSipe.Lib.Food;
using RSipe.Lib.Recipes;
using RSipe.Lib.Swaps;

namespace RSipe.Client.Services;

/// <summary>
/// The recipe as the recipe page and cooking mode show it: the variation, with the catalogue swaps for the member's
/// merged food rules on top (<see cref="RecipeSwaps"/>). They swap nothing until both the rules and the swaps have arrived,
/// and not when the member turned them off (<see cref="IsOff"/>: the original picked, or "Show without swaps").
/// </summary>
public static class SwapView
{
    /// <summary>
    /// Returns the recipe as variation number <paramref name="variation"/> reads it, swapped when the rules ask for it.
    /// <paramref name="rules"/> are the member's, with the guests' when the recipe has any. <paramref name="textLanguage"/> is
    /// the one of the recipe's text on screen, <paramref name="tipLanguage"/> the app's (<see cref="RecipeSwaps.Apply"/>).
    /// </summary>
    public static AppliedRecipe Apply(RecipeDetails recipe, int variation, FoodRulesStore food, CheckedFoodRules rules, SwapStore swaps, string textLanguage, string tipLanguage) =>
        food.Loaded && swaps.Loaded && !IsOff(recipe.Id, food)
            ? RecipeSwaps.Apply(recipe, variation, rules.Merged, swaps.Swaps, textLanguage, tipLanguage)
            : RecipeVariations.Apply(recipe, variation, textLanguage);

    /// <summary>Returns whether the member turned the swaps off for the recipe: it is shown as written, or without swaps.</summary>
    public static bool IsOff(int recipeId, FoodRulesStore food) => food.PickedOriginal(recipeId) || food.SwapsTurnedOff(recipeId);

    /// <summary>Returns whether the rules would swap a line of the recipe as variation <paramref name="variation"/> reads it: the page offers "Show swaps" when they are off.</summary>
    public static bool WouldSwap(RecipeDetails recipe, int variation, FoodRulesStore food, CheckedFoodRules rules, SwapStore swaps, string language) =>
        food.Loaded && swaps.Loaded && RecipeSwaps.Apply(recipe, variation, rules.Merged, swaps.Swaps, language).SwapsMade.Count > 0;
}

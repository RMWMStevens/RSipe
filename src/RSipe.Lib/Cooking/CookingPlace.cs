namespace RSipe.Lib.Cooking;

/// <summary>
/// Where the cook is in one recipe: kept on the device so a reload, a restart or a tab that the phone
/// closed comes back to the same screen.
/// </summary>
/// <param name="RecipeId">The recipe.</param>
/// <param name="Version">The recipe's <c>Version</c> when the place was kept: steps may have moved after it changed.</param>
/// <param name="SavedAt">When the place was last changed.</param>
/// <param name="Servings">The servings the amounts show.</param>
/// <param name="Screen">The open screen.</param>
/// <param name="Ticked">The ingredient lines that are ticked, as positions in the recipe's ingredient list, ascending.</param>
public sealed record CookingPlace(
    int RecipeId, int Version, DateTimeOffset SavedAt, int Servings, CookingScreen Screen, IReadOnlyList<int> Ticked);

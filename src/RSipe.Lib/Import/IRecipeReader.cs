using RSipe.Lib.Recipes;

namespace RSipe.Lib.Import;

/// <summary>
/// Reads a recipe from one to three photos or from pasted text with an AI model. The provider project implements it
/// (<c>RSipe.Providers.Mistral</c>); with no provider set up, nothing is registered. Each call fails with
/// a <see cref="RecipeReadException"/>.
/// </summary>
public interface IRecipeReader
{
    /// <summary>
    /// Reads the recipe in one to three JPEG photos of the same recipe, in page order, in one call. The photos are sent once
    /// and kept nowhere.
    /// </summary>
    Task<RecipeReadResult> ReadPhotosAsync(
        IReadOnlyList<ReadOnlyMemory<byte>> jpegs, IReadOnlyList<IngredientName> checkedIngredients, CancellationToken cancellationToken);

    /// <summary>Reads the recipe in pasted text.</summary>
    Task<RecipeReadResult> ReadTextAsync(string text, IReadOnlyList<IngredientName> checkedIngredients, CancellationToken cancellationToken);
}

/// <summary>What a read found, with the tokens the call used (for the log).</summary>
public sealed record RecipeReadResult(ImportedRecipe Recipe, int InputTokens, int OutputTokens);

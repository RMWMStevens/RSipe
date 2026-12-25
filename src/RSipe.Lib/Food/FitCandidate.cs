using RSipe.Lib.Recipes;

namespace RSipe.Lib.Food;

/// <summary>A variation that <see cref="FitVariation"/> may open: its number, what it is for and its changes.</summary>
/// <param name="Number">As <see cref="RecipeVariations.Apply"/> counts them: positive for the author's, negative for a contributed one.</param>
/// <param name="Code">What the variation is for.</param>
/// <param name="Changes">The changes to the recipe's lines.</param>
/// <param name="IsMine">True for the member's own contributed variation.</param>
/// <param name="NeedsUpdate">True while a contributed variation waits for its maker's save: it never opens on its own.</param>
public sealed record FitCandidate(
    int Number, VariationCode Code, IReadOnlyList<RecipeVariationChange> Changes, bool IsMine = false, bool NeedsUpdate = false);

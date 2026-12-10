using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// A variation as the editor holds it. Its changes and steps point at the recipe's own lines and steps
/// by reference, so they follow a line or a step that moves. <see cref="RecipeEditor.ToSave"/> turns
/// the references into positions.
/// </summary>
public sealed class VariationDraft
{
    private static int _nextKey;

    /// <summary>A number that stays with the variation, for the element ids of the editor.</summary>
    public int Key { get; } = Interlocked.Increment(ref _nextKey);

    public string Name { get; set; } = "";

    public VariationCode Code { get; set; }

    public List<ChangeDraft> Changes { get; } = [];

    public List<VariationStepDraft> Steps { get; } = [];
}

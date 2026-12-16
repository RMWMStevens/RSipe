using RSipe.Lib.Text;

namespace RSipe.Lib.Recipes;

/// <summary>
/// Takes the invisible characters out of the texts of a save (<see cref="InvisibleText"/>), before the server checks
/// and stores it. The source link is left to its own rule. A list or an entry that is missing stays missing, so the
/// rules still report it.
/// </summary>
public static class RecipeCleaning
{
    public static RecipeSave Clean(RecipeSave save) => save with
    {
        Name = InvisibleText.Remove(save.Name)!,
        Description = InvisibleText.Remove(save.Description),
        SourceName = InvisibleText.Remove(save.SourceName),
        SourceBrand = InvisibleText.Remove(save.SourceBrand),
        Ingredients = Each(save.Ingredients, Line)!,
        Steps = Each(save.Steps, step => step with { Text = InvisibleText.Remove(step.Text)! })!,
        Variations = Each(save.Variations, variation => variation with
        {
            Name = InvisibleText.Remove(variation.Name)!,
            Changes = Each(variation.Changes, Change)!,
            Steps = Each(variation.Steps, Step)!,
        }),
    };

    public static ContributedVariationSave Clean(ContributedVariationSave save) => save with
    {
        Name = InvisibleText.Remove(save.Name)!,
        Changes = Each(save.Changes, Change)!,
        Steps = Each(save.Steps, Step)!,
    };

    private static RecipeVariationChangeSave Change(RecipeVariationChangeSave change) =>
        change with { To = change.To is null ? null : Line(change.To) };

    private static RecipeVariationStep Step(RecipeVariationStep step) => step with { Text = InvisibleText.Remove(step.Text)! };

    private static RecipeIngredientSave Line(RecipeIngredientSave line) => line with
    {
        NewIngredientName = InvisibleText.Remove(line.NewIngredientName),
        Section = InvisibleText.Remove(line.Section),
        Note = InvisibleText.Remove(line.Note),
    };

    // The list comes from JSON: it can be missing, and so can any of its entries.
    private static IReadOnlyList<T>? Each<T>(IReadOnlyList<T>? items, Func<T, T> clean)
        where T : class =>
        items is null ? null : [.. items.Select(item => item is null ? item! : clean(item))];
}

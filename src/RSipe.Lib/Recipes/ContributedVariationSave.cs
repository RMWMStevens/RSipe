namespace RSipe.Lib.Recipes;

/// <summary>
/// The body of an add or a save of a contributed variation: the fields of <see cref="RecipeVariationSave"/>, and the
/// <see cref="Version"/> of the recipe the editor read, because a change and a step point at the recipe's lines and
/// steps by position. Another version gives a 409.
/// </summary>
public sealed record ContributedVariationSave(
    int Version,
    string Name,
    IReadOnlyList<RecipeVariationChangeSave> Changes,
    IReadOnlyList<RecipeVariationStep> Steps,
    VariationCode Code = VariationCode.Other)
{
    /// <summary>The same fields as an author's variation, for the rules and the coverage check they share.</summary>
    public RecipeVariationSave AsVariation() => new(Name, Changes, Steps, Code);
}

/// <summary>A contributed variation on the Account page: where it is, and whether it needs an update.</summary>
public sealed record MyVariation(int Id, int RecipeId, string RecipeName, string Name, VariationCode Code, bool NeedsUpdate);

namespace RSipe.Lib.Import;

/// <summary>The answer of a link import: the recipe, or the reason there is none.</summary>
public sealed record LinkImportAnswer(ImportedRecipe? Recipe, LinkImportReason? Reason);

namespace RSipe.Lib.Import;

/// <summary>The answer of a photo or text import that an AI reads: the recipe, or the reason there is none.</summary>
public sealed record AiImportAnswer(ImportedRecipe? Recipe, AiImportReason? Reason);

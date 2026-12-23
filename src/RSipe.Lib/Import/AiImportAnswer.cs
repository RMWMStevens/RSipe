namespace RSipe.Lib.Import;

/// <summary>The answer of a photo or text import that an AI reads: the recipe, the reason there is none, or both when the parser read the text because the AI was not available.</summary>
public sealed record AiImportAnswer(ImportedRecipe? Recipe, AiImportReason? Reason);

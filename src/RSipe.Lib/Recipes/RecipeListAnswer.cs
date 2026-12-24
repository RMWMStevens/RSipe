namespace RSipe.Lib.Recipes;

/// <summary>The recipes a search answers, and the words the typo rule corrected, as the reader sees them.</summary>
public sealed record RecipeListAnswer(RecipeSummary[] Recipes, IReadOnlyList<SearchCorrection> Corrections);

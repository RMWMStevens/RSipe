namespace RSipe.Lib.Recipes;

/// <summary>The recipes a search answers, and the words the typo rule corrected: each typed word normalized, its suggestions as the reader sees them.</summary>
public sealed record RecipeListAnswer(RecipeSummary[] Recipes, IReadOnlyList<SearchCorrection> Corrections);

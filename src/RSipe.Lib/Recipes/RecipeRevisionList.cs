namespace RSipe.Lib.Recipes;

/// <summary>A recipe's history: its name as it is now, and its versions, newest first.</summary>
public sealed record RecipeRevisionList(string Name, IReadOnlyList<RecipeRevisionSummary> Revisions);

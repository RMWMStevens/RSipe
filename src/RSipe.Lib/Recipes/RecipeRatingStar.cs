namespace RSipe.Lib.Recipes;

/// <summary>One member's stars on a recipe, as one reader gets them.</summary>
/// <param name="By">The writer's name, or <see langword="null"/> for the reader's own stars.</param>
/// <param name="WouldMakeAgain">The stars of the row that is the recipe's one number.</param>
public sealed record RecipeRatingStar(string? By, int WouldMakeAgain, int? Taste, int? TimeRight, int? Ease);

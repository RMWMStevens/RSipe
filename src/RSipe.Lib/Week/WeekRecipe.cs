using RSipe.Lib.Recipes;

namespace RSipe.Lib.Week;

/// <summary>
/// What the week plan needs of a recipe: its name, whether it can be used (a recipe that is a draft again cannot), how it
/// counts servings and the names of its ingredients by catalogue id, in the language the text is for.
/// </summary>
public sealed record WeekRecipe(int Id, string Name, bool IsAvailable, YieldUnit YieldUnit, IReadOnlyDictionary<int, string> Ingredients);

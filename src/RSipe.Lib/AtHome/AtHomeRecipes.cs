namespace RSipe.Lib.AtHome;

/// <summary>
/// The recipes that use something on the At home list: <see cref="Mine"/> from the caller's start screen,
/// <see cref="Others"/> from other members, each at most <see cref="AtHomeRules.RecipesMax"/>, those that use the most
/// items first and then the newest.
/// </summary>
public sealed record AtHomeRecipes(AtHomeRecipe[] Mine, AtHomeRecipe[] Others);

namespace RSipe.Lib.Recipes;

/// <summary>
/// The recipe a copy was made from, for its "Based on" line. <see cref="RecipeId"/> is <see langword="null"/> when that recipe
/// was deleted, and <see cref="Name"/> is then the last name it had. <see cref="AuthorName"/> is <see langword="null"/> for a
/// member who left, and on the share page. <see cref="Language"/> is the language of the name, or <see langword="null"/>.
/// </summary>
public sealed record RecipeBasedOn(int? RecipeId, string Name, string? AuthorName, string? Language = null);

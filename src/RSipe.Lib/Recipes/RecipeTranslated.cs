namespace RSipe.Lib.Recipes;

/// <summary>
/// The recipe as a reader in each language reads it, when some of its texts were translated into that language
/// (machine translation, <c>RecipeTranslator</c>). Each copy holds the original text where no translation exists
/// (yet). A language with nothing translated is null: the reader sees the original.
/// </summary>
public sealed record RecipeTranslated(RecipeDetails? Dutch, RecipeDetails? English);

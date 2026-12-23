namespace RSipe.Lib.Recipes;

/// <summary>
/// The recipe as a reader in each language reads it, when some of its texts were translated into that language
/// (machine translation, <c>RecipeTranslator</c>). Each copy holds the original text where no translation exists
/// (yet). A language with nothing translated is null: the reader sees the original.
/// </summary>
public sealed record RecipeTranslated(RecipeDetails? Dutch, RecipeDetails? English)
{
    /// <summary>The members who corrected a text that reads in Dutch, newest first; null for a member who left ("former member").</summary>
    public string?[] DutchImprovedBy { get; init; } = [];

    /// <summary>The members who corrected a text that reads in English, newest first; null for a member who left.</summary>
    public string?[] EnglishImprovedBy { get; init; } = [];
}

namespace RSipe.Lib.Translation;

/// <summary>The two languages recipes are written and translated in. The stored language is the string of <see cref="RSipe.Lib.Recipes.RecipeLanguages"/>.</summary>
public enum TextLanguage
{
    Dutch = 1,
    English = 2,
}

public static class TextLanguages
{
    /// <summary>Returns the language code of the app: <c>nl</c> or <c>en</c>.</summary>
    public static string Code(this TextLanguage language) => language == TextLanguage.Dutch ? "nl" : "en";

    /// <summary>Returns the language of a code (<c>nl</c> or <c>en</c>), or null for anything else, such as no language.</summary>
    public static TextLanguage? Parse(string? code) => code switch
    {
        "nl" => TextLanguage.Dutch,
        "en" => TextLanguage.English,
        _ => null,
    };

    /// <summary>Returns the language a text in <paramref name="language"/> is translated into.</summary>
    public static TextLanguage Target(this TextLanguage language) => language == TextLanguage.Dutch ? TextLanguage.English : TextLanguage.Dutch;
}

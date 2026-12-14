namespace RSipe.Lib.Translation;

/// <summary>
/// The language a member wrote a recipe or a contributed variation in, as the translation service detected it. The numbers are stored,
/// so they never change.
/// </summary>
public enum TextLanguage
{
    Dutch = 1,
    English = 2,

    /// <summary>Neither Dutch nor English: such a text gets no translation.</summary>
    Other = 3,
}

public static class TextLanguages
{
    /// <summary>The language code of the app: <c>nl</c> or <c>en</c>; null for <see cref="TextLanguage.Other"/>.</summary>
    public static string? Code(this TextLanguage language) => language switch
    {
        TextLanguage.Dutch => "nl",
        TextLanguage.English => "en",
        _ => null,
    };

    /// <summary>Returns the language of a code (<c>nl</c>, <c>en</c>; anything else is <see cref="TextLanguage.Other"/>).</summary>
    public static TextLanguage Parse(string? code) => code?.Trim().ToLowerInvariant() switch
    {
        "nl" => TextLanguage.Dutch,
        "en" => TextLanguage.English,
        _ => TextLanguage.Other,
    };

    /// <summary>Returns the language a text in <paramref name="language"/> is translated into; null for <see cref="TextLanguage.Other"/>.</summary>
    public static TextLanguage? Target(this TextLanguage language) => language switch
    {
        TextLanguage.Dutch => TextLanguage.English,
        TextLanguage.English => TextLanguage.Dutch,
        _ => null,
    };
}

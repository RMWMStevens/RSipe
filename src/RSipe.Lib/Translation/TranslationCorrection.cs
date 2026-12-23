namespace RSipe.Lib.Translation;

/// <summary>One owner of texts on the correction page: the recipe itself, an author's variation, or a contributed variation.</summary>
/// <param name="Key"><c>recipe</c>, <c>v:{n}</c> for the author's variation n, or <c>c:{id}</c> for a contributed variation; a save sends it back.</param>
/// <param name="Title">The variation's name in its own language; null for the recipe itself.</param>
public sealed record TranslationCorrectionOwner(string Key, string? Title, CorrectionField[] Fields);

/// <summary>The correction page of one recipe in one language: each translated text with its original above it.</summary>
/// <param name="SourceLanguage">The language of the originals, <c>nl</c> or <c>en</c>.</param>
/// <param name="TargetLanguage">The language the translations read in, the language of the address.</param>
public sealed record TranslationCorrectionPage(string SourceLanguage, string TargetLanguage, TranslationCorrectionOwner[] Owners);

/// <summary>One changed text in a save: the original's fingerprint, the translation the member saw when the page loaded, and the new text.</summary>
public sealed record TranslationCorrectionSaveField(string Hash, string Seen, string Text);

/// <summary>The changed texts of one owner.</summary>
public sealed record TranslationCorrectionSaveOwner(string Key, TranslationCorrectionSaveField[] Fields);

/// <summary>A member's save of corrections: only the changed texts, each with the fingerprint of its original.</summary>
public sealed record TranslationCorrectionSave(TranslationCorrectionSaveOwner[] Owners)
{
    /// <summary>False when the body left out a list, or a list holds a null.</summary>
    public bool IsComplete() => Owners?.All(owner => owner?.Fields?.All(field => field is not null) == true) == true;
}

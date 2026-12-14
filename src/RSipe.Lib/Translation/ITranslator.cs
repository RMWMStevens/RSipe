namespace RSipe.Lib.Translation;

/// <summary>
/// Detects the language of recipe text and translates it between Dutch and English. One removable provider
/// implements it (<c>RSipe.Providers.Translation</c>).
/// </summary>
public interface ITranslator
{
    /// <summary>
    /// Detects the language of <see cref="TranslationRequest.Texts"/> and, for Dutch or English, returns each text in the other
    /// language, and each name of <see cref="TranslationRequest.Names"/> in its other language.
    /// </summary>
    /// <exception cref="TranslationException">The call failed; its <see cref="TranslationException.Failure"/> says how.</exception>
    Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken);
}

/// <param name="Texts">The texts to translate, by key. All are in one language.</param>
/// <param name="Glossary">The catalogue's names of the ingredients in the texts, so a step uses the word the ingredient list uses.</param>
/// <param name="Names">Ingredient names that exist in one language only, each to be named in the other.</param>
public sealed record TranslationRequest(
    IReadOnlyDictionary<string, string> Texts,
    IReadOnlyList<GlossaryEntry> Glossary,
    IReadOnlyList<NameToTranslate> Names);

public sealed record GlossaryEntry(string Dutch, string English);

/// <param name="From">The language <paramref name="Name"/> is in: the name goes into the other one.</param>
public sealed record NameToTranslate(string Key, string Name, TextLanguage From);

/// <param name="Language">The language of the request's texts (<see cref="TextLanguage.Other"/> when no text was sent).</param>
/// <param name="Texts">The translations by key; a key the provider left out has none.</param>
/// <param name="Names">The translated ingredient names by key.</param>
public sealed record TranslationResult(
    TextLanguage Language,
    IReadOnlyDictionary<string, string> Texts,
    IReadOnlyDictionary<string, string> Names,
    TranslationUsage Usage);

/// <summary>The tokens one call used, as the provider counted them.</summary>
public sealed record TranslationUsage(int InputTokens, int OutputTokens);

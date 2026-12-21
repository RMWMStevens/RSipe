namespace RSipe.Lib.Translation;

/// <summary>
/// Translates recipe text between Dutch and English. One removable provider implements it (<c>RSipe.Providers.Mistral</c>).
/// </summary>
public interface ITranslator
{
    /// <summary>
    /// Returns each of <see cref="TranslationRequest.Texts"/> in the language other than <see cref="TranslationRequest.From"/>, and each name
    /// of <see cref="TranslationRequest.Names"/> in its other language.
    /// </summary>
    /// <exception cref="TranslationException">The call failed; its <see cref="TranslationException.Failure"/> says how.</exception>
    Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken);
}

/// <param name="From">The language of <paramref name="Texts"/>: the member's choice for the recipe.</param>
/// <param name="Texts">The texts to translate, by key. All are in <paramref name="From"/>.</param>
/// <param name="Glossary">The catalogue's names of the ingredients in the texts, so a step uses the word the ingredient list uses.</param>
/// <param name="Names">Ingredient names that exist in one language only, each to be named in the other.</param>
/// <param name="Previous">A fix call only: the first answer's texts for these keys, so the provider sees what it said before.</param>
/// <param name="Flagged">A fix call only: the words or numbers a program found wrong in each text, by key.</param>
public sealed record TranslationRequest(
    TextLanguage From,
    IReadOnlyDictionary<string, string> Texts,
    IReadOnlyList<GlossaryEntry> Glossary,
    IReadOnlyList<NameToTranslate> Names,
    IReadOnlyDictionary<string, string>? Previous = null,
    IReadOnlyDictionary<string, IReadOnlyList<string>>? Flagged = null);

public sealed record GlossaryEntry(string Dutch, string English);

/// <param name="From">The language <paramref name="Name"/> is in: the name goes into the other one.</param>
public sealed record NameToTranslate(string Key, string Name, TextLanguage From);

/// <param name="Texts">The translations by key; a key the provider left out has none.</param>
/// <param name="Names">The translated ingredient names by key.</param>
public sealed record TranslationResult(
    IReadOnlyDictionary<string, string> Texts,
    IReadOnlyDictionary<string, string> Names,
    TranslationUsage Usage);

/// <summary>The tokens one call used, as the provider counted them.</summary>
public sealed record TranslationUsage(int InputTokens, int OutputTokens);

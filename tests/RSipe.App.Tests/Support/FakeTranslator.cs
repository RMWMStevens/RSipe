using RSipe.Lib.Translation;

namespace RSipe.App.Tests.Support;

/// <summary>
/// A translation service that answers without a network. Each text comes back with its target language in square brackets in front of it,
/// or as the text set in <see cref="Known"/>. It keeps every request. It detects <see cref="Language"/>, English unless set, and fails every
/// call while <see cref="Fail"/> is set.
/// </summary>
public sealed class FakeTranslator : ITranslator
{
    public List<TranslationRequest> Calls { get; } = [];

    public TextLanguage Language { get; set; } = TextLanguage.English;

    public TranslationFailure? Fail { get; set; }

    public Dictionary<string, string> Known { get; } = [];

    public int InputTokens { get; set; } = 120;

    public int OutputTokens { get; set; } = 80;

    public Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken)
    {
        Calls.Add(request);
        if (Fail is { } failure)
            throw new TranslationException(failure, "The fake translator was told to fail");

        var language = request.Texts.Count == 0 ? TextLanguage.Other : Language;
        var texts = language.Target() is { } target
            ? request.Texts.ToDictionary(pair => pair.Key, pair => Known.GetValueOrDefault(pair.Value) ?? $"[{target.Code()}] {pair.Value}")
            : [];
        var names = request.Names.ToDictionary(
            name => name.Key,
            name => $"[{name.From.Target()!.Value.Code()}] {name.Name}");
        return Task.FromResult(new TranslationResult(language, texts, names, new TranslationUsage(InputTokens, OutputTokens)));
    }
}

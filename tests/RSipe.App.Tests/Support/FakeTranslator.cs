using RSipe.Lib.Translation;

namespace RSipe.App.Tests.Support;

/// <summary>
/// A translation service that answers without a network. Each text and each ingredient name comes back with its target language in square brackets in front of it,
/// or as the text set in <see cref="Known"/>. It keeps every request, and fails every call while <see cref="Fail"/> is set.
/// </summary>
public sealed class FakeTranslator : ITranslator
{
    public List<TranslationRequest> Calls { get; } = [];

    public TranslationFailure? Fail { get; set; }

    public Dictionary<string, string> Known { get; } = [];

    /// <summary>Keys the fake leaves out of its answer, as a model that skips a text does.</summary>
    public HashSet<string> LeaveOut { get; } = [];

    /// <summary>Runs while a call is under way, before the answer: what a member can do while the provider works.</summary>
    public Func<Task>? DuringCall { get; set; }

    /// <summary>
    /// Answers a call with this instead of the default, by call index (0-based) and request; null keeps the default answer.
    /// The func may throw a <see cref="TranslationException"/>, as a failing provider does.
    /// </summary>
    public Func<int, TranslationRequest, TranslationResult?>? Override { get; set; }

    public int InputTokens { get; set; } = 120;

    public int OutputTokens { get; set; } = 80;

    public async Task<TranslationResult> TranslateAsync(TranslationRequest request, CancellationToken cancellationToken)
    {
        Calls.Add(request);
        if (Fail is { } failure)
            throw new TranslationException(failure, "The fake translator was told to fail");

        if (DuringCall is { } during)
        {
            await during();
        }

        if (Override is { } over && over(Calls.Count - 1, request) is { } overridden)
        {
            return overridden;
        }

        var target = request.From.Target();
        var texts = request.Texts.Where(pair => !LeaveOut.Contains(pair.Key))
            .ToDictionary(pair => pair.Key, pair => Known.GetValueOrDefault(pair.Value) ?? $"[{target.Code()}] {pair.Value}");
        var names = request.Names.ToDictionary(name => name.Key, name => Known.GetValueOrDefault(name.Name) ?? $"[{name.From.Target().Code()}] {name.Name}");
        return new TranslationResult(texts, names, new TranslationUsage(InputTokens, OutputTokens));
    }
}

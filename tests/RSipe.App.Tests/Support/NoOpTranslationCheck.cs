using RSipe.App.Translations;
using RSipe.Lib.Translation;

namespace RSipe.App.Tests.Support;

/// <summary>A translation check that flags nothing, so a fake translator's answers are stored as they are.</summary>
public sealed class NoOpTranslationCheck : ITranslationCheck
{
    public IReadOnlyList<TranslationFlag> Flags(string source, string translation, TextLanguage target, TranslationRequest request) => [];
}

using RSipe.App.Recipes;
using RSipe.Lib.Recipes;
using RSipe.Lib.Translation;

namespace RSipe.App.Translations;

/// <summary>The outcome of a read or a save of translation corrections.</summary>
public sealed record CorrectionResult(
    RecipeOutcome Outcome,
    TranslationCorrectionPage? Page = null,
    IReadOnlyList<RuleError>? Errors = null,
    TimeSpan Wait = default)
{
    public static CorrectionResult Of(RecipeOutcome outcome) => new(outcome);
}

using RSipe.Client.Services;
using RSipe.Lib.Import;

namespace RSipe.Client.Components;

/// <summary>What the Import page does with the answer of an AI text read.</summary>
public static class TextImportRouting
{
    /// <summary>The ways an AI text read can go.</summary>
    public enum Decision
    {
        /// <summary>The AI read the text: use its recipe.</summary>
        UseAiRecipe,

        /// <summary>No AI is set up, or Mistral refuses the key: the browser parser reads the text, without a notice.</summary>
        ReadOnDevice,

        /// <summary>The AI was not available: the browser parser reads the text, and the draft says so.</summary>
        ReadOnDeviceWithNotice,

        /// <summary>The AI found no recipe: an error, no draft.</summary>
        NoRecipe,
    }

    /// <summary>
    /// The decision for one answer. A signed-out answer is handled by the page before this is asked.
    /// Every answer that is not a recipe and not <see cref="AiImportReason.NoRecipe"/> falls back to the
    /// parser, so a pasted text always imports.
    /// </summary>
    public static Decision Decide(ApiResult<AiImportAnswer> result)
    {
        if (result.Outcome == ApiOutcome.Ok && result.Value?.Recipe is not null)
            return Decision.UseAiRecipe;

        var reason = result.Outcome == ApiOutcome.Invalid ? result.Value?.Reason : null;
        if (reason == AiImportReason.NoRecipe)
            return Decision.NoRecipe;

        // No reason (no answer, over the limit, a failed call) also says the AI was not available; NotSetUp is the only reason without a notice.
        return reason is not { } value || SaysAiNotAvailable(value)
            ? Decision.ReadOnDeviceWithNotice
            : Decision.ReadOnDevice;
    }

    /// <summary>
    /// True when the reason says the AI was not available, so the draft's banner says so. False for
    /// <see cref="AiImportReason.NotSetUp"/>: no AI is set up at all, or the key was refused, and that gives no line.
    /// </summary>
    public static bool SaysAiNotAvailable(AiImportReason reason) => reason != AiImportReason.NotSetUp;
}

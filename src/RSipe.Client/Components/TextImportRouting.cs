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

        return reason == AiImportReason.NotSetUp ? Decision.ReadOnDevice : Decision.ReadOnDeviceWithNotice;
    }
}

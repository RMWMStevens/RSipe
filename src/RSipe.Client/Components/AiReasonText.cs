using Microsoft.Extensions.Localization;
using RSipe.Client.Resources;
using RSipe.Lib.Import;

namespace RSipe.Client.Components;

/// <summary>The words that say why an AI import found no recipe, for the Import page and the cards on Home.</summary>
public static class AiReasonText
{
    public static string Of(IStringLocalizer<ImportStrings> words, AiImportReason? reason) => reason switch
    {
        AiImportReason.NotSetUp => words["ErrAiNotSetUp"],
        AiImportReason.Paused => words["ErrAiPaused"],
        AiImportReason.Busy => words["ErrAiBusy"],
        AiImportReason.NoRecipe => words["ErrAiNoRecipe"],
        AiImportReason.TimedOut => words["ErrAiTimedOut"],
        AiImportReason.Stopped => words["ErrAiStopped"],
        _ => words["ErrAiFailed"],
    };
}

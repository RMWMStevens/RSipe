using RSipe.Lib.Import;

namespace RSipe.Client.Components;

/// <summary>The rule for the banner of a pasted text the server started no job for.</summary>
public static class TextImportRouting
{
    /// <summary>
    /// True when the reason says the AI was not available, so the draft's banner says so. False for
    /// <see cref="AiImportReason.NotSetUp"/>: no AI is set up at all, or the key was refused, and that gives no line.
    /// No reason (no answer, over the limit, a failed call) also says the AI was not available.
    /// </summary>
    public static bool SaysAiNotAvailable(AiImportReason? reason) => reason != AiImportReason.NotSetUp;
}

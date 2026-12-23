namespace RSipe.Lib.Import;

/// <summary>
/// One job in the member's list, for a card on Home. <paramref name="Reason"/> is set for a failed job, and for a done text job
/// that the parser read (the AI was not available); <paramref name="RecipeName"/> for a done one (empty when the read found no name).
/// <paramref name="PhotoCount"/> is 0 for a job that reads a pasted text. <paramref name="Seconds"/> is the time since the upload,
/// by the server's clock.
/// </summary>
public sealed record ImportJobSummary(
    int Id, ImportJobStatus Status, AiImportReason? Reason, string? RecipeName, int PhotoCount, int Seconds);

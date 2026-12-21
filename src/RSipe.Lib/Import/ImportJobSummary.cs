namespace RSipe.Lib.Import;

/// <summary>
/// One job in the member's list, for a card on Home. <paramref name="Reason"/> is set for a failed job, and
/// <paramref name="RecipeName"/> for a done one (empty when the read found no name).
/// <paramref name="Seconds"/> is the time since the upload, by the server's clock.
/// </summary>
public sealed record ImportJobSummary(
    int Id, ImportJobStatus Status, AiImportReason? Reason, string? RecipeName, int PhotoCount, int Seconds);

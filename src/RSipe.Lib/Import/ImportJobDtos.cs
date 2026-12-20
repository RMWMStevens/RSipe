namespace RSipe.Lib.Import;

/// <summary>Where a photo import job is. <see cref="Reading"/> becomes <see cref="Done"/> or <see cref="Failed"/>, and then stays so.</summary>
public enum ImportJobStatus
{
    /// <summary>The AI is reading the photos, or the job waits for its turn.</summary>
    Reading,

    /// <summary>The read has a recipe, and the job waits for the member to open it.</summary>
    Done,

    /// <summary>The read gave no recipe; <see cref="ImportJobSummary.Reason"/> says why.</summary>
    Failed,
}

/// <summary>The 202 answer of a photo import: the id of the job that reads the photos.</summary>
public sealed record ImportJobStarted(int Id);

/// <summary>
/// One job in the member's list, for a card on Home. <paramref name="Reason"/> is set for a failed job, and
/// <paramref name="RecipeName"/> for a done one (empty when the read found no name).
/// <paramref name="Seconds"/> is the time since the upload, by the server's clock.
/// </summary>
public sealed record ImportJobSummary(
    int Id, ImportJobStatus Status, AiImportReason? Reason, string? RecipeName, int PhotoCount, int Seconds);

namespace RSipe.Lib.Import;

/// <summary>
/// Where an import job is. <see cref="Reading"/> becomes <see cref="Done"/> or <see cref="Failed"/>, and then stays so.
/// Stored as its number, so keep the numbers.
/// </summary>
public enum ImportJobStatus
{
    /// <summary>The AI is reading the photos or the text, or the job waits for its turn.</summary>
    Reading = 0,

    /// <summary>The read has a recipe, and the job waits for the member to open it.</summary>
    Done = 1,

    /// <summary>The read gave no recipe; <see cref="ImportJobSummary.Reason"/> says why.</summary>
    Failed = 2,
}

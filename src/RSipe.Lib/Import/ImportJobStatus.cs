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

using RSipe.Lib.Import;

namespace RSipe.DAL.Entities;

/// <summary>
/// One photo import of a member: the photos are read in the background, and the job holds the read until the member
/// opens it as a draft, removes it, or the daily sweep deletes it 30 days after it finished. The photos are never stored,
/// only the text the AI read from them. The user row stays when the member leaves, so the delete does not cascade:
/// AccountOrchestrator removes their jobs by hand. See docs/features/photo-import.md.
/// </summary>
public sealed class ImportJob
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public ImportJobStatus Status { get; set; }

    /// <summary>Why a failed job failed; null for the others.</summary>
    public AiImportReason? Reason { get; set; }

    /// <summary>The recipe's name from the read, for the card; null until the job is done.</summary>
    public string? RecipeName { get; set; }

    /// <summary>The read, as the JSON of an <c>ImportedRecipe</c>; null until the job is done.</summary>
    public string? ResultJson { get; set; }

    /// <summary>How many photos the member sent (1 to 3).</summary>
    public int PhotoCount { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>When the job became done or failed; null while it reads.</summary>
    public DateTime? FinishedAt { get; set; }
}

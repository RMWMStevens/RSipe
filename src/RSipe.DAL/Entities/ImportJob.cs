using RSipe.Lib.Import;

namespace RSipe.DAL.Entities;

/// <summary>
/// One import of a member, of photos or of pasted text: the read runs in the background, and the job holds the read until the member
/// opens it as a draft, removes it, or the daily sweep deletes it 30 days after it finished. A text job (<see cref="PhotoCount"/> 0)
/// holds the parser's recipe from its start, so a restart loses nothing; the pasted text itself is never stored. The photos are never
/// stored, only the text the AI read from them. The user row stays when the member leaves, so the delete does not cascade:
/// AccountOrchestrator removes their jobs by hand. See docs/features/import-jobs.md.
/// </summary>
public sealed class ImportJob
{
    public int Id { get; set; }

    public int UserId { get; set; }

    public ImportJobStatus Status { get; set; }

    /// <summary>Why a failed job failed, or why a done text job was read by the parser; null for the others.</summary>
    public AiImportReason? Reason { get; set; }

    /// <summary>The recipe's name, for the card and the push: set when the job ends done; null while it reads and for a failed job.</summary>
    public string? RecipeName { get; set; }

    /// <summary>The recipe as the JSON of an <c>ImportedRecipe</c>: the read when the job is done, the parser's from the start of a text job; null for a failed job, which keeps nothing.</summary>
    public string? ResultJson { get; set; }

    /// <summary>How many photos the member sent (1 to 3); 0 means the job reads a pasted text.</summary>
    public int PhotoCount { get; set; }

    public DateTime CreatedAt { get; set; }

    /// <summary>When the job became done or failed; null while it reads.</summary>
    public DateTime? FinishedAt { get; set; }
}

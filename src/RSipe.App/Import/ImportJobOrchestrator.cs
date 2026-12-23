using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Push;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Import;

namespace RSipe.App.Import;

/// <summary>
/// The import jobs of the members, of photos and of pasted text: makes a job, lists and reads a member's jobs, removes one, and ends
/// one when its read is done. A text job holds the parser's recipe from its start, so a read that fails ends as done with that recipe
/// (the reason says why the AI was not available), or as failed when the parser found nothing. A job that still reads <see cref="StopAfter"/>
/// after it was made, and that the <see cref="ImportJobQueue"/> does not hold (the app restarted), is ended when it is listed, read,
/// removed or swept, and the member gets the push then: the app does no database work at its start. See docs/features/import-jobs.md.
/// </summary>
public sealed class ImportJobOrchestrator(
    RSipeDbContext database,
    ImportJobQueue queue,
    ImportNoticeOrchestrator notices,
    TimeProvider clock,
    ILogger<ImportJobOrchestrator> logger)
{
    /// <summary>How long after it was made a job that the queue does not hold is ended as stopped.</summary>
    public static readonly TimeSpan StopAfter = TimeSpan.FromSeconds(180);

    /// <summary>How long a done or failed job stays before the sweep deletes it.</summary>
    public static readonly TimeSpan KeepFor = TimeSpan.FromDays(30);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Makes a job that reads the photos, queues them with the picked language, and returns the job's id.</summary>
    public async Task<int> StartAsync(int userId, IReadOnlyList<ReadOnlyMemory<byte>> photos, string? language, CancellationToken cancellationToken)
    {
        var job = new ImportJob { UserId = userId, Status = ImportJobStatus.Reading, PhotoCount = photos.Count, CreatedAt = Now };
        database.ImportJobs.Add(job);
        await database.SaveChangesAsync(cancellationToken);
        queue.Add(new ImportJobWork(job.Id, userId, photos, null, language));
        return job.Id;
    }

    /// <summary>
    /// Makes a job that reads a pasted text, queues it with the picked language, and returns the job's id. The parser reads the text
    /// now and its recipe, with the picked language, goes in the job row, so a restart loses nothing, a failed read keeps the pick,
    /// and the pasted text itself is never stored; a read that fails ends as done with that recipe (<see cref="EndFailedReadAsync"/>).
    /// </summary>
    public async Task<int> StartTextAsync(int userId, string text, string? language, CancellationToken cancellationToken)
    {
        var parsed = RecipeTextParser.Parse(text) with { Language = language };
        var job = new ImportJob
        {
            UserId = userId,
            Status = ImportJobStatus.Reading,
            PhotoCount = 0,
            ResultJson = JsonSerializer.Serialize(parsed, RSipeJsonContext.Default.ImportedRecipe),
            CreatedAt = Now,
        };
        database.ImportJobs.Add(job);
        await database.SaveChangesAsync(cancellationToken);
        queue.Add(new ImportJobWork(job.Id, userId, [], text, language));
        return job.Id;
    }

    /// <summary>The member's jobs, newest first.</summary>
    public async Task<ImportJobSummary[]> ListAsync(int userId, CancellationToken cancellationToken)
    {
        await EndStoppedAsync(userId, cancellationToken);
        var now = Now;
        var rows = await database.ImportJobs.AsNoTracking()
            .Where(row => row.UserId == userId)
            .OrderByDescending(row => row.Id)
            .Select(row => new { row.Id, row.Status, row.Reason, row.RecipeName, row.PhotoCount, row.CreatedAt })
            .ToListAsync(cancellationToken);
        return rows
            .Select(row => new ImportJobSummary(row.Id, row.Status, row.Reason, row.RecipeName, row.PhotoCount, (int)Math.Max(0, (now - row.CreatedAt).TotalSeconds)))
            .ToArray();
    }

    /// <summary>
    /// What a job holds: the recipe of a done job, with the reason when the parser read it, or the reason of a failed one. Found is
    /// false for no such job of the member (404); Answer is null for a job that still reads (409).
    /// </summary>
    public async Task<(bool Found, AiImportAnswer? Answer)> ReadAsync(int userId, int jobId, CancellationToken cancellationToken)
    {
        await EndStoppedAsync(userId, cancellationToken);
        var job = await database.ImportJobs.AsNoTracking().FirstOrDefaultAsync(row => row.Id == jobId && row.UserId == userId, cancellationToken);
        if (job is null)
            return (false, null);

        return job.Status switch
        {
            ImportJobStatus.Done => (true, new AiImportAnswer(JsonSerializer.Deserialize(job.ResultJson!, RSipeJsonContext.Default.ImportedRecipe), job.Reason)),
            ImportJobStatus.Failed => (true, new AiImportAnswer(null, job.Reason ?? AiImportReason.Failed)),
            _ => (true, null),
        };
    }

    /// <summary>Removes a done or failed job. Returns null for no such job of the member, false for a job that still reads.</summary>
    public async Task<bool?> RemoveAsync(int userId, int jobId, CancellationToken cancellationToken)
    {
        await EndStoppedAsync(userId, cancellationToken);
        var status = await database.ImportJobs.AsNoTracking()
            .Where(row => row.Id == jobId && row.UserId == userId)
            .Select(row => (ImportJobStatus?)row.Status)
            .FirstOrDefaultAsync(cancellationToken);
        if (status is null)
            return null;
        if (status == ImportJobStatus.Reading)
            return false;

        await database.ImportJobs.Where(row => row.Id == jobId && row.UserId == userId).ExecuteDeleteAsync(cancellationToken);
        return true;
    }

    /// <summary>Ends a job that reads as done, with the recipe the AI read. A job that is not reading any more is left alone.</summary>
    public async Task DoneAsync(int jobId, ImportedRecipe recipe, CancellationToken cancellationToken)
    {
        var json = JsonSerializer.Serialize(recipe, RSipeJsonContext.Default.ImportedRecipe);
        var now = Now;
        await database.ImportJobs.Where(row => row.Id == jobId && row.Status == ImportJobStatus.Reading)
            .ExecuteUpdateAsync(
                set => set.SetProperty(row => row.Status, ImportJobStatus.Done)
                    .SetProperty(row => row.RecipeName, recipe.Name)
                    .SetProperty(row => row.ResultJson, json)
                    .SetProperty(row => row.FinishedAt, now),
                cancellationToken);
    }

    /// <summary>Ends a job that reads as failed, with the reason, and drops the recipe the row holds: a failed job keeps nothing. A job that is not reading any more is left alone.</summary>
    public async Task<bool> FailedAsync(int jobId, AiImportReason reason, CancellationToken cancellationToken)
    {
        var now = Now;
        return await database.ImportJobs.Where(row => row.Id == jobId && row.Status == ImportJobStatus.Reading)
            .ExecuteUpdateAsync(
                set => set.SetProperty(row => row.Status, ImportJobStatus.Failed)
                    .SetProperty(row => row.Reason, (AiImportReason?)reason)
                    .SetProperty(row => row.ResultJson, (string?)null)
                    .SetProperty(row => row.FinishedAt, now),
                cancellationToken) > 0;
    }

    /// <summary>
    /// Ends a job whose read failed with <paramref name="reason"/>, for both kinds. A text job (<see cref="ImportJob.PhotoCount"/> 0)
    /// whose reason is not <see cref="AiImportReason.NoRecipe"/> and whose parser recipe, in the row since the job was made, has an
    /// ingredient or a step ends as done with that recipe and the reason (the draft's banner says the AI was not available), and the
    /// recipe's name goes in the row for the card and the push. Every other case ends as failed: a photo job with the reason, a text
    /// job whose parser found nothing as <see cref="AiImportReason.NoRecipe"/>, and an empty answer from the AI as NoRecipe too. A job
    /// that is not reading any more is left alone. Returns whether the job was ended, whether it ended as done, and the recipe's name.
    /// </summary>
    public async Task<(bool Ended, bool Done, string? Name)> EndFailedReadAsync(int jobId, AiImportReason reason, CancellationToken cancellationToken)
    {
        var job = await database.ImportJobs.AsNoTracking()
            .FirstOrDefaultAsync(row => row.Id == jobId && row.Status == ImportJobStatus.Reading, cancellationToken);
        if (job is null)
            return (false, false, null);

        if (job.PhotoCount != 0 || reason == AiImportReason.NoRecipe)
        {
            return await FailedAsync(jobId, reason, cancellationToken)
                ? (true, false, null)
                : (false, false, null);
        }

        var parsed = JsonSerializer.Deserialize(job.ResultJson!, RSipeJsonContext.Default.ImportedRecipe)!;
        if (parsed.Ingredients.Count == 0 && parsed.Steps.Count == 0)
        {
            return await FailedAsync(jobId, AiImportReason.NoRecipe, cancellationToken)
                ? (true, false, null)
                : (false, false, null);
        }

        var now = Now;
        var ended = await database.ImportJobs.Where(row => row.Id == jobId && row.Status == ImportJobStatus.Reading)
            .ExecuteUpdateAsync(
                set => set.SetProperty(row => row.Status, ImportJobStatus.Done)
                    .SetProperty(row => row.Reason, (AiImportReason?)reason)
                    .SetProperty(row => row.RecipeName, parsed.Name)
                    .SetProperty(row => row.FinishedAt, now),
                cancellationToken) > 0;
        return (ended, ended, parsed.Name);
    }

    /// <summary>Ends the jobs, of one member or of all (<paramref name="userId"/> null), that read for too long and that no read holds, and pushes each member.</summary>
    private async Task EndStoppedAsync(int? userId, CancellationToken cancellationToken)
    {
        var cutoff = Now - StopAfter;
        var reading = await database.ImportJobs.AsNoTracking()
            .Where(row => row.Status == ImportJobStatus.Reading && row.CreatedAt < cutoff && (userId == null || row.UserId == userId))
            .Select(row => new { row.Id, row.UserId })
            .ToListAsync(cancellationToken);
        foreach (var job in reading.Where(job => !queue.Holds(job.Id)))
        {
            // One ending for both kinds: a text job keeps the parser's recipe, a photo job ends failed.
            var (ended, done, name) = await EndFailedReadAsync(job.Id, AiImportReason.Stopped, cancellationToken);
            if (ended)
            {
                await TellAsync(job.UserId, job.Id, done, name, cancellationToken);
            }
        }
    }

    /// <summary>Sends the member the push for a job that ended. A push that fails is logged and never changes the job.</summary>
    internal async Task TellAsync(int userId, int jobId, bool done, string? name, CancellationToken cancellationToken)
    {
        try
        {
            await notices.SendAsync(userId, jobId, done, name, cancellationToken);
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            logger.LogError(exception, "The push for import job {JobId} failed", jobId);
        }
    }

    /// <summary>The daily sweep: ends stopped jobs, then deletes the done and failed jobs that finished <see cref="KeepFor"/> ago.</summary>
    public async Task<int> SweepAsync(CancellationToken cancellationToken)
    {
        await EndStoppedAsync(null, cancellationToken);
        var before = Now - KeepFor;
        return await database.ImportJobs.Where(row => row.FinishedAt != null && row.FinishedAt < before).ExecuteDeleteAsync(cancellationToken);
    }
}

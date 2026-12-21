using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using RSipe.App.Push;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib;
using RSipe.Lib.Import;

namespace RSipe.App.Import;

/// <summary>
/// The photo import jobs of the members: makes a job, lists and reads a member's jobs, removes one, and ends one when its
/// read is done. A job that still reads <see cref="StopAfter"/> after it was made, and that the <see cref="ImportJobQueue"/>
/// does not hold (the app restarted), is ended as <see cref="AiImportReason.Stopped"/> when it is listed, read or swept, and
/// the member gets the "could not be read" push then: the app does no database work at its start. See docs/features/photo-import.md.
/// </summary>
public sealed class ImportJobOrchestrator(
    RSipeDbContext database,
    ImportJobQueue queue,
    ImportNoticeOrchestrator notices,
    TimeProvider clock,
    ILogger<ImportJobOrchestrator> logger)
{
    /// <summary>How long a job may read, with the wait for its turn, before a restart is the only reason it still does.</summary>
    public static readonly TimeSpan StopAfter = TimeSpan.FromSeconds(180);

    /// <summary>How long a done or failed job stays before the sweep deletes it.</summary>
    public static readonly TimeSpan KeepFor = TimeSpan.FromDays(30);

    private DateTime Now => clock.GetUtcNow().UtcDateTime;

    /// <summary>Makes a job that reads, queues its photos, and returns the job's id.</summary>
    public async Task<int> StartAsync(int userId, IReadOnlyList<ReadOnlyMemory<byte>> photos, CancellationToken cancellationToken)
    {
        var job = new ImportJob { UserId = userId, Status = ImportJobStatus.Reading, PhotoCount = photos.Count, CreatedAt = Now };
        database.ImportJobs.Add(job);
        await database.SaveChangesAsync(cancellationToken);
        queue.Add(new ImportJobWork(job.Id, userId, photos));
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
    /// What a job holds: the recipe of a done job, or the reason of a failed one. Returns <see langword="null"/> for no such job
    /// of the member (404), and the status <see cref="ImportJobStatus.Reading"/> with no answer for a job that still reads.
    /// </summary>
    public async Task<(ImportJobStatus Status, AiImportAnswer? Answer)?> ReadAsync(int userId, int jobId, CancellationToken cancellationToken)
    {
        await EndStoppedAsync(userId, cancellationToken);
        var job = await database.ImportJobs.AsNoTracking().FirstOrDefaultAsync(row => row.Id == jobId && row.UserId == userId, cancellationToken);
        if (job is null)
            return null;

        return job.Status switch
        {
            ImportJobStatus.Done => (job.Status, new AiImportAnswer(JsonSerializer.Deserialize(job.ResultJson!, RSipeJsonContext.Default.ImportedRecipe), null)),
            ImportJobStatus.Failed => (job.Status, new AiImportAnswer(null, job.Reason ?? AiImportReason.Failed)),
            _ => (job.Status, null),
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

    /// <summary>Ends a job that reads as failed, with the reason. A job that is not reading any more is left alone.</summary>
    public async Task<bool> FailedAsync(int jobId, AiImportReason reason, CancellationToken cancellationToken)
    {
        var now = Now;
        return await database.ImportJobs.Where(row => row.Id == jobId && row.Status == ImportJobStatus.Reading)
            .ExecuteUpdateAsync(
                set => set.SetProperty(row => row.Status, ImportJobStatus.Failed)
                    .SetProperty(row => row.Reason, (AiImportReason?)reason)
                    .SetProperty(row => row.FinishedAt, now),
                cancellationToken) > 0;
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
            if (await FailedAsync(job.Id, AiImportReason.Stopped, cancellationToken))
            {
                await TellAsync(job.UserId, job.Id, false, null, cancellationToken);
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

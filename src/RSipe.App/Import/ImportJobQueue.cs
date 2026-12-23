using System.Collections.Concurrent;
using System.Threading.Channels;

namespace RSipe.App.Import;

/// <summary>An import that waits for the AI: the job, what is read (the photos, or the pasted text, kept in memory only), and the language the member picked (null for the automatic choice).</summary>
public sealed record ImportJobWork(int JobId, int UserId, IReadOnlyList<ReadOnlyMemory<byte>> Photos, string? Text, string? Language);

/// <summary>
/// The imports that wait for their read, photos and pasted text together. The orchestrator that makes a job adds it here and the call answers 202; the
/// <see cref="ImportJobService"/> reads them. One per app. The queue lives in memory, so a restart empties it: a job that
/// still reads and that this queue does not hold is reported as stopped (<see cref="ImportJobOrchestrator"/>).
/// </summary>
public sealed class ImportJobQueue
{
    private readonly Channel<ImportJobWork> _channel = Channel.CreateUnbounded<ImportJobWork>();
    private readonly ConcurrentDictionary<int, byte> _held = new();

    public void Add(ImportJobWork work)
    {
        _held[work.JobId] = 0;
        _channel.Writer.TryWrite(work);
    }

    public IAsyncEnumerable<ImportJobWork> ReadAllAsync(CancellationToken cancellationToken) => _channel.Reader.ReadAllAsync(cancellationToken);

    /// <summary>True while the job waits or is being read in this run of the app.</summary>
    public bool Holds(int jobId) => _held.ContainsKey(jobId);

    /// <summary>Called when the read of a job has ended.</summary>
    public void Release(int jobId) => _held.TryRemove(jobId, out _);
}

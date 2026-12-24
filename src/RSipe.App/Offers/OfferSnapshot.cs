using System.Text.Json;
using System.Threading;
using Microsoft.Extensions.Logging;
using RSipe.App.Hosting;
using RSipe.Lib.Offers;

namespace RSipe.App.Offers;

/// <summary>
/// The matched offers of every chain, in memory and in one JSON file beside the database, so a restart or a deploy
/// shows them at once without a new fetch. The offers stay out of the database and the backup: only the euros off
/// per cooked meal are kept there. A chain is replaced as a whole: a fetch that fails halfway leaves the chain's
/// older offers in place. The file is written to a temporary name and moved into place, so a reader never sees half
/// a file.
/// </summary>
public sealed class OfferSnapshot
{
    private readonly string _filePath;
    private readonly ILogger<OfferSnapshot> _logger;
    private readonly Lock _gate = new();
    private IReadOnlyList<ChainSnapshot> _chains = [];

    public OfferSnapshot(string filePath, ILogger<OfferSnapshot> logger)
    {
        _filePath = filePath;
        _logger = logger;
        Load();
    }

    /// <summary>The chains as they are now; the list is replaced, never changed, so a reader keeps its own copy.</summary>
    public IReadOnlyList<ChainSnapshot> Chains
    {
        get
        {
            lock (_gate)
            {
                return _chains;
            }
        }
    }

    public ChainSnapshot? Chain(string key) => Chains.FirstOrDefault(chain => chain.Key == key);

    /// <summary>
    /// Replaces one chain in memory and in the file. The offers that are missing from the new chain go to its
    /// <see cref="ChainSnapshot.Past"/> for a while (<see cref="OfferHistory"/>).
    /// </summary>
    public void Replace(ChainSnapshot chain)
    {
        lock (_gate)
        {
            if (_chains.FirstOrDefault(known => known.Key == chain.Key) is { } old)
            {
                var past = OfferHistory.Keep(old.Offers, old.Past ?? [], chain.Offers,
                    AmsterdamTime.DateOf(old.FetchedAt), AmsterdamTime.DateOf(chain.FetchedAt));
                chain = chain with { Past = past };
            }

            _chains = [.. _chains.Where(known => known.Key != chain.Key), chain];
            Save();
        }
    }

    private void Load()
    {
        if (!File.Exists(_filePath))
        {
            return;
        }

        try
        {
            var bytes = File.ReadAllBytes(_filePath);
            var file = JsonSerializer.Deserialize(bytes, OfferSnapshotJsonContext.Default.OfferSnapshotFile);
            if (file is null || file.Version != OfferSnapshotFile.CurrentVersion)
            {
                _logger.LogWarning("The offers file has an unknown version; it is left out");
                return;
            }

            _chains = file.Chains;
        }
        catch (Exception exception) when (exception is IOException or JsonException or UnauthorizedAccessException)
        {
            _logger.LogWarning("The offers file could not be read: {Error}", exception.GetType().Name);
        }
    }

    private void Save()
    {
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            var bytes = JsonSerializer.SerializeToUtf8Bytes(
                new OfferSnapshotFile(OfferSnapshotFile.CurrentVersion, [.. _chains]),
                OfferSnapshotJsonContext.Default.OfferSnapshotFile);
            var temporary = _filePath + ".tmp";
            File.WriteAllBytes(temporary, bytes);
            File.Move(temporary, _filePath, overwrite: true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning("The offers file could not be written: {Error}", exception.GetType().Name);
        }
    }
}

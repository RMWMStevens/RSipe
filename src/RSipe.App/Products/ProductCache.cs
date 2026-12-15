using RSipe.Lib.Products;

namespace RSipe.App.Products;

/// <summary>
/// Keeps the answers of the product source in memory for a day, so a box that is scanned again asks Open Food Facts nothing.
/// Only a found or an unknown product is kept, never a failed call. Memory only: a restart empties it, and nothing of
/// Open Food Facts reaches a table.
/// </summary>
public sealed class ProductCache(TimeProvider clock)
{
    /// <summary>How long an answer is kept.</summary>
    public static readonly TimeSpan Lifetime = TimeSpan.FromDays(1);

    /// <summary>The most answers kept. At this many, the expired ones go first, and when none is left the oldest half.</summary>
    public const int Capacity = 1000;

    private readonly Dictionary<string, (DateTimeOffset At, ProductLookup Lookup)> _answers = new(StringComparer.Ordinal);
    private readonly Lock _lock = new();

    /// <summary>Returns <see langword="true"/> and the answer when one is kept and not older than <see cref="Lifetime"/>.</summary>
    public bool TryGet(string barcode, out ProductLookup lookup)
    {
        lock (_lock)
        {
            if (_answers.TryGetValue(barcode, out var kept) && clock.GetUtcNow() - kept.At < Lifetime)
            {
                lookup = kept.Lookup;
                return true;
            }
        }

        lookup = ProductLookup.Unavailable;
        return false;
    }

    /// <summary>Keeps the answer. A failed call (<see cref="ProductLookupStatus.Unavailable"/>) is not kept.</summary>
    public void Put(string barcode, ProductLookup lookup)
    {
        if (lookup.Status == ProductLookupStatus.Unavailable)
            return;

        var now = clock.GetUtcNow();
        lock (_lock)
        {
            if (_answers.Count >= Capacity && !_answers.ContainsKey(barcode))
            {
                Trim(now);
            }

            _answers[barcode] = (now, lookup);
        }
    }

    private void Trim(DateTimeOffset now)
    {
        foreach (var barcode in _answers.Where(entry => now - entry.Value.At >= Lifetime).Select(entry => entry.Key).ToList())
        {
            _answers.Remove(barcode);
        }

        if (_answers.Count < Capacity)
            return;

        foreach (var barcode in _answers.OrderBy(entry => entry.Value.At).Take(Capacity / 2).Select(entry => entry.Key).ToList())
        {
            _answers.Remove(barcode);
        }
    }
}

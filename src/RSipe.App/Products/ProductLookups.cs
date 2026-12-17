using RSipe.App.Hosting;
using RSipe.Lib.Products;

namespace RSipe.App.Products;

/// <summary>
/// Asks the product source for a box, through the one-day memory (<see cref="ProductCache"/>) and a limit on the calls the app makes
/// for all members together, so Open Food Facts' 100 reads a minute is never reached. Over the limit, the answer is "unavailable".
/// </summary>
public sealed class ProductLookups(IProductSource source, ProductCache cache, RequestLimits limits, ILogger<ProductLookups> logger)
{
    private static readonly TimeSpan Window = TimeSpan.FromMinutes(1);

    public async Task<ProductLookup> LookupAsync(string barcode, CancellationToken cancellationToken)
    {
        if (cache.TryGet(barcode, out var kept))
            return kept;

        if (limits.TryCount("product-source", ProductRules.SourceCallsPerMinute, Window) is not null)
        {
            logger.LogWarning("Product source not asked: the app is at its limit of {Limit} calls a minute", ProductRules.SourceCallsPerMinute);
            return ProductLookup.Unavailable;
        }

        var lookup = await source.LookupAsync(barcode, cancellationToken);
        cache.Put(barcode, lookup);
        return lookup;
    }

    public Task<ProductPhoto?> DownloadPhotoAsync(ProductInfo product, CancellationToken cancellationToken) =>
        source.DownloadPhotoAsync(product, cancellationToken);
}

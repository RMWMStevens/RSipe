using RSipe.Lib.Products;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The product source of an app that no test gave one: a call throws, so a test that scans without naming a
/// <see cref="FakeProductSource"/> fails instead of asking the real Open Food Facts.
/// </summary>
public sealed class NoNetworkProductSource : IProductSource
{
    public Task<ProductLookup> LookupAsync(string barcode, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("This test gave the app no product source: set AppFactory.ProductSource.");

    public Task<ProductPhoto?> DownloadPhotoAsync(ProductInfo product, CancellationToken cancellationToken) =>
        throw new InvalidOperationException("This test gave the app no product source: set AppFactory.ProductSource.");
}

using RSipe.Lib.Products;
using RSipe.Lib.Tests.Photos;

namespace RSipe.App.Tests.Support;

/// <summary>
/// A product source for the tests, in place of Open Food Facts: it knows the boxes a test gives it, counts the calls, and can act as
/// if the service were down. Its photo is a synthetic JPEG with an Exif segment, so a test sees the server remove it.
/// </summary>
public sealed class FakeProductSource : IProductSource
{
    /// <summary>A valid EAN-13 the tests use for a box the source knows.</summary>
    public const string Rice = "5412345678908";

    /// <summary>A valid EAN-13 the source does not know.</summary>
    public const string Unknown = "4006381333931";

    private readonly Dictionary<string, ProductInfo> _products = new(StringComparer.Ordinal);

    public FakeProductSource() => Add(Rice, new ProductInfo("Basmati rice", "Knorr", ["gluten", "milk"], "https://images.example/front.jpg", "https://images.example/front.200.jpg"));

    /// <summary>The calls to <see cref="LookupAsync"/>.</summary>
    public int Lookups { get; private set; }

    /// <summary>The calls to <see cref="DownloadPhotoAsync"/>.</summary>
    public int Downloads { get; private set; }

    /// <summary>True makes every lookup answer "unavailable".</summary>
    public bool Down { get; set; }

    /// <summary>The photo the source returns, or <see langword="null"/> for none.</summary>
    public ProductPhoto? Photo { get; set; } = new(JpegKit.Make(400, 300, extra: JpegKit.Exif()), JpegKit.Make(200, 150, extra: JpegKit.Comment()));

    public void Add(string barcode, ProductInfo info) => _products[barcode] = info;

    public Task<ProductLookup> LookupAsync(string barcode, CancellationToken cancellationToken)
    {
        Lookups++;
        if (Down)
            return Task.FromResult(ProductLookup.Unavailable);

        return Task.FromResult(_products.TryGetValue(barcode, out var info) ? new ProductLookup(ProductLookupStatus.Found, info) : ProductLookup.NotFound);
    }

    public Task<ProductPhoto?> DownloadPhotoAsync(ProductInfo product, CancellationToken cancellationToken)
    {
        Downloads++;
        return Task.FromResult(Photo);
    }
}

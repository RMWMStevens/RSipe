namespace RSipe.Lib.Products;

/// <summary>
/// Looks up a product box by its barcode. One removable provider implements it (<c>RSipe.Providers.OpenFoodFacts</c>).
/// </summary>
public interface IProductSource
{
    /// <summary>
    /// Asks for the box with this barcode (the stored form, see <see cref="Barcode"/>). A failed call does not throw: it returns
    /// <see cref="ProductLookupStatus.Unavailable"/>.
    /// </summary>
    Task<ProductLookup> LookupAsync(string barcode, CancellationToken cancellationToken);

    /// <summary>
    /// Downloads the front photo of <paramref name="product"/>: the large and the small version, from the source's own image host
    /// only. Returns <see langword="null"/> when there is none or a download fails.
    /// </summary>
    Task<ProductPhoto?> DownloadPhotoAsync(ProductInfo product, CancellationToken cancellationToken);
}

public enum ProductLookupStatus
{
    Found,
    NotFound,

    /// <summary>The call failed, timed out or gave an answer that could not be read.</summary>
    Unavailable,
}

public sealed record ProductLookup(ProductLookupStatus Status, ProductInfo? Product = null)
{
    public static ProductLookup NotFound { get; } = new(ProductLookupStatus.NotFound);

    public static ProductLookup Unavailable { get; } = new(ProductLookupStatus.Unavailable);
}

/// <param name="Name">The product's name, or <see langword="null"/>.</param>
/// <param name="Brand">The brand, or <see langword="null"/>.</param>
/// <param name="Allergens">The allergens the source names, as short English words such as "milk".</param>
/// <param name="LargeImageUrl">The address of the front photo, or <see langword="null"/>.</param>
/// <param name="SmallImageUrl">The address of the small front photo, or <see langword="null"/>.</param>
public sealed record ProductInfo(
    string? Name,
    string? Brand,
    IReadOnlyList<string> Allergens,
    string? LargeImageUrl,
    string? SmallImageUrl)
{
    public bool HasPhoto => LargeImageUrl is not null && SmallImageUrl is not null;
}

/// <summary>The two JPEG versions of a front photo, as the source sent them.</summary>
public sealed record ProductPhoto(byte[] Large, byte[] Small);

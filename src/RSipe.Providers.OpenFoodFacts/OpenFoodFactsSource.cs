using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RSipe.Lib.Photos;
using RSipe.Lib.Products;

namespace RSipe.Providers.OpenFoodFacts;

/// <summary>
/// Asks Open Food Facts (OFF) for a product by its barcode, with the v2 product call, and downloads its front photo. The answer is
/// JSON from outside: every field is read with a type check and cut to a length, and a call that fails, times out or gives bad JSON is
/// "unavailable", never an exception. No cookies and no redirects: the call goes to the configured host only, and a photo only to the
/// configured image host over https.
/// </summary>
public sealed class OpenFoodFactsSource(HttpClient http, IOptions<OpenFoodFactsOptions> options, ILogger<OpenFoodFactsSource> logger) : IProductSource
{
    private const string Fields = "product_name,brands,allergens_tags,image_front_url,image_front_small_url";

    /// <summary>The most bytes of an answer read: more than any product holds.</summary>
    internal const int AnswerMaxBytes = 256 * 1024;

    private const int TextMax = 120;

    public async Task<ProductLookup> LookupAsync(string barcode, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var address = new Uri(new Uri(settings.BaseAddress), $"/api/v2/product/{barcode}.json?fields={Fields}");
        try
        {
            using var timeout = TimeoutFor(settings, cancellationToken);
            using var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return ProductLookup.NotFound;

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Open Food Facts answered {StatusCode}", (int)response.StatusCode);
                return ProductLookup.Unavailable;
            }

            var body = await ReadAsync(response, AnswerMaxBytes, timeout.Token);
            return body is null ? ProductLookup.Unavailable : Parse(body);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or TaskCanceledException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Open Food Facts could not be reached: {Error}", exception.GetType().Name);
            return ProductLookup.Unavailable;
        }
    }

    public async Task<ProductPhoto?> DownloadPhotoAsync(ProductInfo product, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        if (!IsImageAddress(product.LargeImageUrl, settings.ImageHost, out var large) || !IsImageAddress(product.SmallImageUrl, settings.ImageHost, out var small))
            return null;

        try
        {
            using var timeout = TimeoutFor(settings, cancellationToken);
            var largeBytes = await DownloadAsync(large!, PhotoLimits.LargeBytes, timeout.Token);
            var smallBytes = largeBytes is null ? null : await DownloadAsync(small!, PhotoLimits.SmallBytes, timeout.Token);
            return smallBytes is null ? null : new ProductPhoto(largeBytes!, smallBytes);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or TaskCanceledException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("An Open Food Facts photo could not be downloaded: {Error}", exception.GetType().Name);
            return null;
        }
    }

    /// <summary>
    /// Returns <see langword="true"/> for an https address on <paramref name="imageHost"/> with no user, no query and the default port.
    /// </summary>
    internal static bool IsImageAddress(string? address, string imageHost, out Uri? uri)
    {
        uri = null;
        if (string.IsNullOrWhiteSpace(address) || !Uri.TryCreate(address, UriKind.Absolute, out var parsed))
            return false;

        if (parsed.Scheme != Uri.UriSchemeHttps || !string.Equals(parsed.Host, imageHost, StringComparison.OrdinalIgnoreCase)
            || parsed.UserInfo.Length > 0 || !parsed.IsDefaultPort || parsed.Query.Length > 0)
        {
            return false;
        }

        uri = parsed;
        return true;
    }

    private async Task<byte[]?> DownloadAsync(Uri address, int maxBytes, CancellationToken cancellationToken)
    {
        using var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
        if (!response.IsSuccessStatusCode)
            return null;

        return await ReadAsync(response, maxBytes, cancellationToken);
    }

    // Reads at most maxBytes; a longer answer is refused, not cut.
    private static async Task<byte[]?> ReadAsync(HttpResponseMessage response, int maxBytes, CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength > maxBytes)
            return null;

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
                return null;

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }

    private static CancellationTokenSource TimeoutFor(OpenFoodFactsOptions settings, CancellationToken cancellationToken)
    {
        var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
        return timeout;
    }

    internal static ProductLookup Parse(byte[] body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return ProductLookup.Unavailable;

            // Status 0 is "product not found". An answer with no readable status is not one Open Food Facts gives.
            var status = root.TryGetProperty("status", out var value) && value.ValueKind == JsonValueKind.Number && value.TryGetInt32(out var number) ? number : -1;
            if (status == 0)
                return ProductLookup.NotFound;

            if (status != 1 || !root.TryGetProperty("product", out var product) || product.ValueKind != JsonValueKind.Object)
                return ProductLookup.Unavailable;

            var info = new ProductInfo(
                Text(product, "product_name"),
                FirstBrand(Text(product, "brands")),
                Allergens(product),
                Text(product, "image_front_url", 300),
                Text(product, "image_front_small_url", 300));
            return new ProductLookup(ProductLookupStatus.Found, info);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException)
        {
            return ProductLookup.Unavailable;
        }
    }

    private static string? Text(JsonElement element, string name, int max = TextMax) =>
        element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String && value.GetString() is { } text && text.Trim().Length > 0
            ? Clean(text, max)
            : null;

    // Control characters become spaces, so a name can't carry a line break into a page or a log.
    private static string Clean(string text, int max)
    {
        var cleaned = string.Concat(text.Select(character => char.IsControl(character) ? ' ' : character)).Trim();
        return cleaned.Length > max ? cleaned[..max] : cleaned;
    }

    // OFF lists brands as "Knorr,Unilever": the first is the product's.
    private static string? FirstBrand(string? brands) => brands?.Split(',')[0].Trim() is { Length: > 0 } first ? first : null;

    // "en:sesame-seeds" becomes "sesame seeds". A tag in another language prefix is read the same way.
    private static List<string> Allergens(JsonElement product)
    {
        var result = new List<string>();
        if (!product.TryGetProperty("allergens_tags", out var tags) || tags.ValueKind != JsonValueKind.Array)
            return result;

        foreach (var tag in tags.EnumerateArray())
        {
            if (tag.ValueKind != JsonValueKind.String || tag.GetString() is not { } text)
                continue;

            var name = Clean(text[(text.IndexOf(':') + 1)..].Replace('-', ' '), ProductRules.AllergenNameMax);
            if (name.Length > 0 && !result.Contains(name, StringComparer.Ordinal))
            {
                result.Add(name);
            }

            if (result.Count == ProductRules.AllergensMax)
                break;
        }

        return result;
    }
}

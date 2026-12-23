using System.Globalization;
using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RSipe.Lib.Offers;

namespace RSipe.Providers.PrijsProfeet;

/// <summary>
/// Asks PrijsProfeet for one page of a chain's running offers. The answer is JSON from outside: every field is read
/// with a type check, an answer over <see cref="AnswerMaxBytes"/> is refused, and a call that fails, times out or
/// gives bad JSON is a failed page, never an exception. No cookies and no redirects: the call goes to the configured
/// host only.
/// </summary>
public sealed class PrijsProfeetSource(HttpClient http, IOptions<PrijsProfeetOptions> options, TimeProvider clock, ILogger<PrijsProfeetSource> logger) : IOfferSource
{
    /// <summary>The most bytes of an answer read: a page of 100 rows was about 146 KiB when measured.</summary>
    internal const int AnswerMaxBytes = 256 * 1024;

    public async Task<OfferPageAnswer> GetPageAsync(string chainKey, int page, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var address = new Uri(new Uri(settings.BaseAddress), $"/api/v1/products/promotional/all?retailer={Uri.EscapeDataString(chainKey)}&page={page}&page_size={IOfferSource.PageSize}");
        try
        {
            using var timeout = TimeoutFor(settings, cancellationToken);
            using var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (response.StatusCode is HttpStatusCode.TooManyRequests or HttpStatusCode.ServiceUnavailable)
            {
                logger.LogWarning("PrijsProfeet answered {StatusCode} for chain {Chain}, page {Page}", (int)response.StatusCode, chainKey, page);
                return new OfferPageAnswer(OfferPageStatus.RetryLater, [], false, RetryAfter(response, clock), 0);
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("PrijsProfeet answered {StatusCode} for chain {Chain}, page {Page}", (int)response.StatusCode, chainKey, page);
                return OfferPageAnswer.Failed;
            }

            var body = await ReadAsync(response, AnswerMaxBytes, timeout.Token);
            if (body is null)
            {
                logger.LogWarning("PrijsProfeet's answer for chain {Chain}, page {Page} is over {Max} bytes", chainKey, page, AnswerMaxBytes);
                return OfferPageAnswer.Failed;
            }

            var answer = Parse(body);
            if (answer.Status != OfferPageStatus.Ok)
            {
                logger.LogWarning("PrijsProfeet's answer for chain {Chain}, page {Page} could not be read", chainKey, page);
            }

            return answer;
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or TaskCanceledException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("PrijsProfeet could not be reached: {Error}", exception.GetType().Name);
            return OfferPageAnswer.Failed;
        }
    }

    internal static OfferPageAnswer Parse(byte[] body)
    {
        try
        {
            using var document = JsonDocument.Parse(body);
            var root = document.RootElement;
            if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("products", out var products) || products.ValueKind != JsonValueKind.Array)
            {
                return OfferPageAnswer.Failed;
            }

            // Set when the chain filter could not be applied: the rows then come from every chain.
            var filterIgnored = root.TryGetProperty("retailer_filter", out var filter) && filter.ValueKind != JsonValueKind.Null;
            var total = Integer(root, "total");
            if (total is null or < 0)
            {
                return OfferPageAnswer.Failed;
            }

            var rows = new List<OfferProductRow>();
            foreach (var element in products.EnumerateArray())
            {
                if (Row(element) is not { } row)
                {
                    return OfferPageAnswer.Failed;
                }

                rows.Add(row);
            }

            return new OfferPageAnswer(OfferPageStatus.Ok, rows, filterIgnored, null, total.Value);
        }
        catch (Exception exception) when (exception is JsonException or InvalidOperationException or FormatException or InvalidDataException)
        {
            return OfferPageAnswer.Failed;
        }
    }

    private static OfferProductRow? Row(JsonElement element)
    {
        if (element.ValueKind != JsonValueKind.Object)
        {
            return null;
        }

        var productId = Text(element, "product_id");
        var retailer = Text(element, "retailer");
        var name = Text(element, "name");
        var price = Number(element, "price");
        if (productId is null || retailer is null || name is null || price is null)
        {
            return null;
        }

        return new OfferProductRow(
            productId,
            retailer,
            name,
            Text(element, "brand"),
            price,
            Number(element, "original_price"),
            Number(element, "loyalty_price"),
            Text(element, "loyalty_program"),
            Integer(element, "multi_buy_quantity"),
            Number(element, "multi_buy_price"),
            Text(element, "quantity"),
            Text(element, "unified_category"),
            Date(element, "valid_from"),
            Estimated(element) ? null : Date(element, "valid_until"));
    }

    // The API sets valid_until_estimated when the end date is its own guess: the page then leaves the last day out.
    private static bool Estimated(JsonElement element) =>
        element.TryGetProperty("valid_until_estimated", out var value)
        && value.ValueKind == JsonValueKind.True;

    private static string? Text(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.String)
        {
            throw new InvalidDataException($"The field {name} is not a string");
        }

        var text = value.GetString();
        return string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }

    private static decimal? Number(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetDecimal(out var number))
        {
            throw new InvalidDataException($"The field {name} is not a number");
        }

        return number;
    }

    private static int? Integer(JsonElement element, string name)
    {
        if (!element.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        if (value.ValueKind != JsonValueKind.Number || !value.TryGetInt32(out var number))
        {
            throw new InvalidDataException($"The field {name} is not an integer");
        }

        return number;
    }

    private static DateOnly? Date(JsonElement element, string name)
    {
        var text = Text(element, name);
        if (text is null)
        {
            return null;
        }

        if (!DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date))
        {
            throw new InvalidDataException($"The field {name} is not a date");
        }

        return date;
    }

    internal static TimeSpan? RetryAfter(HttpResponseMessage response, TimeProvider clock)
    {
        var header = response.Headers.RetryAfter;
        if (header is null)
        {
            return null;
        }

        if (header.Delta is { } delta)
        {
            return delta;
        }

        if (header.Date is { } date)
        {
            var wait = date - clock.GetUtcNow();
            return wait > TimeSpan.Zero ? wait : null;
        }

        return null;
    }

    // Reads at most maxBytes; a longer answer is refused, not cut. Shared with the logo download.
    internal static async Task<byte[]?> ReadAsync(HttpResponseMessage response, int maxBytes, CancellationToken cancellationToken)
    {
        if (response.Content.Headers.ContentLength > maxBytes)
        {
            return null;
        }

        await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > maxBytes)
            {
                return null;
            }

            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return buffer.ToArray();
    }

    private static CancellationTokenSource TimeoutFor(PrijsProfeetOptions settings, CancellationToken cancellationToken)
    {
        var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
        return timeout;
    }
}

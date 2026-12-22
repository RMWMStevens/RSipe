using System.Diagnostics;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using RSipe.Lib.Import;
using RSipe.Lib.Recipes;

namespace RSipe.App.Import;

/// <summary>
/// Fetches a recipe page for a member and reads its recipe data. The fetch is safe against calls to
/// addresses inside a network: only http and https; every connection, also after a redirect, goes
/// only to port 80 or 443 of a public address that the app checked itself (<see cref="AddressCheck"/>,
/// in the connect callback, so the address checked is the address used); at most 5 redirects; no
/// cookies and no proxy; 10 seconds in all; at most 2 MB; HTTP/3 off.
/// </summary>
public sealed class LinkImporter : IDisposable
{
    /// <summary>The name RSipe gives itself to a site.</summary>
    public const string UserAgent = "RSipe/1.0 (+https://rsipe.com)";

    public const int MaxRedirects = 5;
    public const int MaxBytes = 2 * 1024 * 1024;

    /// <summary>The time one import may take in all: the connection, the redirects and the download.</summary>
    public TimeSpan TimeLimit { get; init; } = TimeSpan.FromSeconds(10);

    /// <summary>The name of the span of one fetch. It carries the scheme and the host only.</summary>
    public const string SourceName = "RSipe.Import";

    private static readonly ActivitySource Source = new(SourceName);

    private static readonly Regex MetaCharsetPattern = new(
        """<meta\s[^>]*?charset\s*=\s*["']?([A-Za-z0-9_:.\-]+)""", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant, TimeSpan.FromMilliseconds(50));

    private readonly HttpClient _http;
    private readonly ILogger<LinkImporter> _logger;

    public LinkImporter(AddressCheck allowed, ILogger<LinkImporter> logger)
    {
        _logger = logger;
        _http = new HttpClient(new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            UseProxy = false,
            // No traceparent header: a recipe site gets no trace id of the app.
            ActivityHeadersPropagator = null,
            AutomaticDecompression = DecompressionMethods.All,
            PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            ConnectCallback = (context, cancellationToken) => ConnectAsync(context, allowed, cancellationToken),
        })
        {
            // The time limit of ImportAsync covers the whole import, so the client sets none of its own.
            Timeout = Timeout.InfiniteTimeSpan,
        };
    }

    /// <summary>
    /// Fetches the page at <paramref name="url"/> and returns its recipe, or why there is none. Logs one
    /// event with the outcome and the host name, never the address or the page.
    /// </summary>
    public async Task<LinkImportAnswer> ImportAsync(string? url, CancellationToken cancellationToken)
    {
        var link = url?.Trim() ?? "";
        if (link.Length == 0 || link.Length > RecipeRules.SourceLinkMax || !RecipeRules.IsWebLink(link))
            return Finish(null, LinkImportReason.BadLink, host: null);

        var uri = new Uri(link);
        using var activity = Source.StartActivity("import link");
        activity?.SetTag("url.scheme", uri.Scheme);
        activity?.SetTag("server.address", uri.Host);

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limit.CancelAfter(TimeLimit);
        try
        {
            var (html, reason) = await FetchAsync(uri, limit.Token);
            if (html is null)
                return Finish(null, reason, uri.Host);

            return RecipeJsonLd.TryRead(html, link, out var recipe)
                ? Finish(recipe, null, uri.Host)
                : Finish(null, LinkImportReason.NoRecipe, uri.Host);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return Finish(null, LinkImportReason.Unreachable, uri.Host);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            return Finish(null, IsRefusedAddress(exception) ? LinkImportReason.NotAllowed : LinkImportReason.Unreachable, uri.Host);
        }
    }

    public void Dispose() => _http.Dispose();

    // Follows the redirects by hand, so each target is checked again.
    private async Task<(string? Html, LinkImportReason? Reason)> FetchAsync(Uri start, CancellationToken cancellationToken)
    {
        var current = start;
        for (var hop = 0; hop <= MaxRedirects; hop++)
        {
            using var request = new HttpRequestMessage(HttpMethod.Get, current)
            {
                Version = HttpVersion.Version20,
                VersionPolicy = HttpVersionPolicy.RequestVersionOrLower,
            };
            request.Headers.UserAgent.ParseAdd(UserAgent);
            request.Headers.Accept.ParseAdd("text/html,application/xhtml+xml;q=0.9,*/*;q=0.5");

            using var response = await _http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            if ((int)response.StatusCode is >= 300 and < 400 && response.Headers.Location is { } location)
            {
                if (!Uri.TryCreate(current, location, out var next) || !RecipeRules.IsWebLink(next.AbsoluteUri))
                    return (null, LinkImportReason.BadLink);
                current = next;
                continue;
            }

            if (!response.IsSuccessStatusCode)
                return (null, LinkImportReason.Refused);
            if (response.Content.Headers.ContentLength > MaxBytes)
                return (null, LinkImportReason.TooBig);

            try
            {
                var html = await ReadLimitedAsync(response.Content, cancellationToken);
                return html is null ? (null, LinkImportReason.TooBig) : (html, null);
            }
            catch (Exception exception) when (exception is InvalidDataException or InvalidOperationException)
            {
                // A body that does not match its Content-Encoding (gzip or Brotli).
                return (null, LinkImportReason.Unreachable);
            }
        }

        return (null, LinkImportReason.Unreachable);
    }

    // Returns the text of the body, or null when it is larger than the limit.
    private static async Task<string?> ReadLimitedAsync(HttpContent content, CancellationToken cancellationToken)
    {
        await using var stream = await content.ReadAsStreamAsync(cancellationToken);
        using var buffer = new MemoryStream();
        var chunk = new byte[16 * 1024];
        int read;
        while ((read = await stream.ReadAsync(chunk, cancellationToken)) > 0)
        {
            if (buffer.Length + read > MaxBytes)
                return null;
            await buffer.WriteAsync(chunk.AsMemory(0, read), cancellationToken);
        }

        return Decode(buffer.ToArray(), content.Headers.ContentType);
    }

    private static string Decode(byte[] bytes, MediaTypeHeaderValue? contentType)
    {
        try
        {
            var charset = contentType?.CharSet?.Trim('"');
            // No charset in the header: the page may name one in a meta tag, as browsers read it.
            if (string.IsNullOrEmpty(charset))
            {
                charset = MetaCharset(bytes);
            }
            // Browsers read the label iso-8859-1 as windows-1252 (WHATWG Encoding Standard), which holds the curly quotes and dashes of 0x80 to 0x9F.
            if (charset is not null && (charset.Equals("windows-1252", StringComparison.OrdinalIgnoreCase) || charset.Equals("iso-8859-1", StringComparison.OrdinalIgnoreCase)))
                return CodePagesEncodingProvider.Instance.GetEncoding(1252)!.GetString(bytes);
            return (string.IsNullOrEmpty(charset) ? Encoding.UTF8 : Encoding.GetEncoding(charset)).GetString(bytes);
        }
        catch (Exception exception) when (exception is ArgumentException or NotSupportedException)
        {
            return Encoding.UTF8.GetString(bytes);
        }
    }

    // <meta charset="..."> or <meta http-equiv="Content-Type" content="text/html; charset=...">, within the first 1,024 bytes (the HTML
    // standard's prescan). A UTF-16 label there means UTF-8: the tag could not be read as ASCII otherwise.
    private static string? MetaCharset(byte[] bytes)
    {
        var head = Encoding.Latin1.GetString(bytes, 0, Math.Min(bytes.Length, 1024));
        var label = MetaCharsetPattern.Match(head) is { Success: true } match ? match.Groups[1].Value : null;
        return label is not null && label.StartsWith("utf-16", StringComparison.OrdinalIgnoreCase) ? "utf-8" : label;
    }

    // Resolves the name, checks every address with the port, and connects only to those addresses.
    private static async ValueTask<Stream> ConnectAsync(SocketsHttpConnectionContext context, AddressCheck allowed, CancellationToken cancellationToken)
    {
        var host = context.DnsEndPoint.Host;
        var addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
        if (addresses.Length == 0 || addresses.Any(address => !allowed(address, context.DnsEndPoint.Port)))
            throw new AddressRefusedException();

        var socket = new Socket(SocketType.Stream, ProtocolType.Tcp) { NoDelay = true };
        try
        {
            await socket.ConnectAsync(addresses, context.DnsEndPoint.Port, cancellationToken);
            return new NetworkStream(socket, ownsSocket: true);
        }
        catch
        {
            socket.Dispose();
            throw;
        }
    }

    private static bool IsRefusedAddress(Exception exception)
    {
        for (var inner = exception; inner is not null; inner = inner.InnerException)
        {
            if (inner is AddressRefusedException)
                return true;
        }

        return false;
    }

    private LinkImportAnswer Finish(ImportedRecipe? recipe, LinkImportReason? reason, string? host)
    {
        var level = reason == LinkImportReason.NotAllowed ? LogLevel.Warning : LogLevel.Information;
        _logger.Log(level, "Import link {Outcome} for host {Host}", reason?.ToString() ?? "Done", host ?? "none");
        return new LinkImportAnswer(recipe, reason);
    }

    /// <summary>Thrown by the connect callback for an address or port the check refuses.</summary>
    private sealed class AddressRefusedException : Exception;
}

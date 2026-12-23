using System.Net;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using RSipe.Lib.Http;
using RSipe.Lib.Offers;

namespace RSipe.Providers.PrijsProfeet;

/// <summary>
/// Downloads a store's logo file from Wikimedia Commons, by its file name, through Commons' FilePath address.
/// FilePath answers with a redirect to the file itself, so redirects are followed here, and the address they end
/// on is checked: https on a Wikimedia host, nothing else. The caller checks the bytes against the hash it keeps.
/// </summary>
public sealed class CommonsLogoSource(HttpClient http, IOptions<PrijsProfeetOptions> options, TimeProvider clock, ILogger<CommonsLogoSource> logger) : ILogoSource
{
    /// <summary>The most bytes of a logo read: the largest file measured was 57 KiB.</summary>
    internal const int LogoMaxBytes = 256 * 1024;

    private static readonly Uri Commons = new("https://commons.wikimedia.org");

    private static readonly string[] AllowedHosts = ["commons.wikimedia.org", "upload.wikimedia.org"];

    public async Task<LogoAnswer> GetLogoAsync(string fileName, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var address = new Uri(Commons, $"/wiki/Special:FilePath/{Uri.EscapeDataString(fileName)}");
        try
        {
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeout.CancelAfter(TimeSpan.FromSeconds(settings.TimeoutSeconds));
            using var response = await http.GetAsync(address, HttpCompletionOption.ResponseHeadersRead, timeout.Token);
            if (response.StatusCode == HttpStatusCode.TooManyRequests)
            {
                logger.LogWarning("Wikimedia Commons answered 429 for a logo");
                return new LogoAnswer(LogoStatus.RetryLater, null, PrijsProfeetSource.RetryAfter(response, clock));
            }

            if (!response.IsSuccessStatusCode)
            {
                logger.LogWarning("Wikimedia Commons answered {StatusCode} for a logo", (int)response.StatusCode);
                return LogoAnswer.Failed;
            }

            var final = response.RequestMessage?.RequestUri ?? address;
            if (final.Scheme != Uri.UriSchemeHttps || !AllowedHosts.Contains(final.Host, StringComparer.OrdinalIgnoreCase))
            {
                logger.LogWarning("A logo redirect ended off the Wikimedia hosts");
                return LogoAnswer.Failed;
            }

            var bytes = await LimitedRead.ReadAsync(response.Content, LogoMaxBytes, timeout.Token);
            if (bytes is null)
            {
                logger.LogWarning("Wikimedia Commons' answer for a logo is over {Max} bytes", LogoMaxBytes);
                return LogoAnswer.Failed;
            }

            return new LogoAnswer(LogoStatus.Ok, bytes, null);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or InvalidDataException or TaskCanceledException or OperationCanceledException && !cancellationToken.IsCancellationRequested)
        {
            logger.LogWarning("Wikimedia Commons could not be reached: {Error}", exception.GetType().Name);
            return LogoAnswer.Failed;
        }
    }
}

using System.Text;
using RSipe.Client.Services;

namespace RSipe.App.Tests.Support;

/// <summary>
/// The browser's fetch in a test: a fake server written as an <see cref="HttpMessageHandler"/> answers each call, and the reply
/// comes back as js/app.js writes it. A handler that throws <see cref="HttpRequestException"/> is a call with no answer.
/// </summary>
internal sealed class FakeFetch(HttpMessageHandler server) : IBrowserFetch
{
    private readonly HttpMessageInvoker _server = new(server);

    public static ApiClient Client(HttpMessageHandler server, TimeSpan? timeout = null) =>
        timeout is { } limit ? new ApiClient(new FakeFetch(server)) { Timeout = limit } : new ApiClient(new FakeFetch(server));

    public async Task<string> SendAsync(string method, string path, string? json, CancellationToken cancel)
    {
        var request = new HttpRequestMessage(new HttpMethod(method), new Uri(new Uri("http://localhost"), path));
        if (json is not null)
        {
            request.Content = new StringContent(json, Encoding.UTF8, "application/json");
        }

        try
        {
            using var response = await _server.SendAsync(request, cancel);
            var retryAfter = response.Headers.TryGetValues("Retry-After", out var values) ? string.Join(", ", values) : "";
            var corrected = response.Headers.TryGetValues("X-RSipe-Corrected", out var correctedValues) ? string.Join(", ", correctedValues) : "";
            var body = Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync(cancel));
            return $"{(int)response.StatusCode}\n{response.Content.Headers.ContentType}\n{retryAfter}\n{corrected}\n{body}";
        }
        catch (HttpRequestException exception)
        {
            throw new NoAnswerException(exception);
        }
    }
}

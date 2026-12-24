using System.Globalization;
using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace RSipe.Client.Services;

/// <summary>
/// The answer to an API call. <see cref="MediaType"/> is the Content-Type without its parameters, empty when there is none.
/// <see cref="RetryAfter"/> is the wait of a Retry-After header in seconds, or null.
/// </summary>
public sealed record ApiAnswer(HttpStatusCode Status, string MediaType, TimeSpan? RetryAfter, string Body)
{
    /// <summary>
    /// Reads the reply of <c>rsipe.api.send</c> in js/app.js: the status, the Content-Type, the Retry-After and the body, each
    /// on a line of its own; the body is the rest. A header value never holds a line break.
    /// </summary>
    public static ApiAnswer Parse(string reply)
    {
        var parts = reply.Split('\n', 4);
        return new ApiAnswer(
            (HttpStatusCode)int.Parse(parts[0], CultureInfo.InvariantCulture),
            parts[1].Split(';')[0].Trim(),
            int.TryParse(parts[2], NumberStyles.None, CultureInfo.InvariantCulture, out var seconds) ? TimeSpan.FromSeconds(seconds) : null,
            parts[3]);
    }

    /// <summary>Reads the body as JSON.</summary>
    /// <exception cref="JsonException">The body is not this JSON.</exception>
    public T? Read<T>(JsonTypeInfo<T> type) => JsonSerializer.Deserialize(Body, type);
}

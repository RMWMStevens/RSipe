using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace RSipe.App.Hosting;

/// <summary>Reads a request body as JSON of one type, for the endpoints that take a body.</summary>
public static class JsonBody
{
    /// <summary>Returns the body as <typeparamref name="T"/>, or <see langword="null"/> when it is not JSON of that type.</summary>
    public static async Task<T?> ReadAsync<T>(HttpRequest request, JsonTypeInfo<T> type, CancellationToken cancellationToken) where T : class
    {
        if (!request.HasJsonContentType())
            return null;

        try
        {
            return await JsonSerializer.DeserializeAsync(request.Body, type, cancellationToken);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

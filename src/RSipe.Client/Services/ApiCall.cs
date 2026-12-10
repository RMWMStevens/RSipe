using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;

namespace RSipe.Client.Services;

/// <summary>
/// Sends one API call and turns the answer into an <see cref="ApiResult{T}"/> instead of throwing,
/// for <see cref="RecipeApi"/>, <see cref="AccountApi"/> and <see cref="ImportApi"/>.
/// </summary>
internal static class ApiCall
{
    /// <summary>
    /// Sends the call. <paramref name="typeInfo"/> null: the answer has no body that matters, and Ok
    /// carries true. <paramref name="readInvalid"/> reads a 400's body into the result.
    /// </summary>
    public static async Task<ApiResult<T>> SendAsync<T>(
        Func<Task<HttpResponseMessage>> send,
        JsonTypeInfo<T>? typeInfo,
        Func<HttpResponseMessage, Task<ApiResult<T>>> readInvalid,
        ILogger logger)
    {
        try
        {
            using var response = await send();
            switch (response.StatusCode)
            {
                case HttpStatusCode.OK or HttpStatusCode.Created or HttpStatusCode.Accepted or HttpStatusCode.NoContent:
                    if (typeInfo is null)
                        return new(ApiOutcome.Ok, (T)(object)true, []);
                    var value = await response.Content.ReadFromJsonAsync(typeInfo);
                    return value is null ? Failed<T>() : new(ApiOutcome.Ok, value, []);
                case HttpStatusCode.BadRequest:
                    return await readInvalid(response);
                case HttpStatusCode.Unauthorized:
                    return new(ApiOutcome.SignedOut, default, []);
                case HttpStatusCode.Forbidden:
                    return new(ApiOutcome.Forbidden, default, []);
                case HttpStatusCode.NotFound:
                    return new(ApiOutcome.NotFound, default, []);
                case HttpStatusCode.Conflict:
                    return new(ApiOutcome.Conflict, default, []);
                case HttpStatusCode.TooManyRequests:
                    return new(ApiOutcome.TooMany, default, [], response.Headers.RetryAfter?.Delta);
                case HttpStatusCode.ServiceUnavailable:
                    return new(ApiOutcome.Unavailable, default, []);
                default:
                    logger.LogWarning("The API answered {StatusCode}", (int)response.StatusCode);
                    return Failed<T>();
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException)
        {
            logger.LogWarning(exception, "The API could not be reached");
            return Failed<T>();
        }
    }

    public static ApiResult<T> Failed<T>() => new(ApiOutcome.Failed, default, []);
}

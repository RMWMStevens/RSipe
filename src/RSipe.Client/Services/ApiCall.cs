using System.Net;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Recipes;

namespace RSipe.Client.Services;

/// <summary>
/// Sends one API call and turns the answer into an <see cref="ApiResult{T}"/> instead of throwing,
/// for the client's API classes (such as <see cref="RecipeApi"/> and <see cref="WeekApi"/>).
/// A network error, a time-out or a status of <see cref="ApiStatus.IsDown"/> is also reported to the
/// <see cref="ApiStatus"/>, which then checks the health. A 4xx is an answer from the server and is not, and neither is a
/// 503 with a problem body: the app itself sent it.
/// </summary>
internal static class ApiCall
{
    /// <summary>
    /// Sends the call. <paramref name="typeInfo"/> null: the answer has no body that matters, and Ok
    /// carries true. <paramref name="readInvalid"/> reads a 400's body into the result. <paramref name="readConflict"/>, when
    /// given, reads a 409's body into the result, for a call whose 409 can carry a value. <paramref name="readAccepted"/>, when
    /// given, reads a 202's body into the result, for a call whose 202 starts something (an import job). <paramref name="noContentIsOk"/>:
    /// a 204 (no body) is Ok with no value, for a call whose Ok can be empty.
    /// <paramref name="onAnswer"/> runs on a successful answer before its body is read, for a call that also reads a header.
    /// </summary>
    public static async Task<ApiResult<T>> SendAsync<T>(
        Func<Task<ApiAnswer>> send,
        JsonTypeInfo<T>? typeInfo,
        Func<ApiAnswer, ApiResult<T>> readInvalid,
        ILogger logger,
        ApiStatus status,
        Func<ApiAnswer, ApiResult<T>>? readConflict = null,
        Func<ApiAnswer, ApiResult<T>>? readAccepted = null,
        bool noContentIsOk = false,
        Action<ApiAnswer>? onAnswer = null)
    {
        try
        {
            var answer = await send();
            switch (answer.Status)
            {
                case HttpStatusCode.Accepted when readAccepted is not null:
                    return readAccepted(answer);
                case HttpStatusCode.OK or HttpStatusCode.Created or HttpStatusCode.Accepted or HttpStatusCode.NoContent:
                    onAnswer?.Invoke(answer);
                    if (typeInfo is null)
                        return new(ApiOutcome.Ok, (T)(object)true, []);
                    // A 204 has no body to read.
                    if (answer.Status == HttpStatusCode.NoContent)
                        return noContentIsOk ? new(ApiOutcome.Ok, default, []) : Failed<T>();
                    var value = answer.Read(typeInfo);
                    return value is null ? Failed<T>() : new(ApiOutcome.Ok, value, []);
                case HttpStatusCode.BadRequest:
                    return readInvalid(answer);
                case HttpStatusCode.Conflict when readConflict is not null:
                    return readConflict(answer);
                default:
                    // A 503 with a problem body is the app's own answer (the mail could not be sent). A server that is down sends HTML.
                    if (ApiStatus.IsDown((int)answer.Status)
                        && !(answer.Status == HttpStatusCode.ServiceUnavailable && answer.MediaType == "application/problem+json"))
                    {
                        status.ReportFailedCall();
                    }

                    if (OfStatus<T>(answer.Status, answer.RetryAfter) is { } known)
                        return known;

                    logger.LogWarning("The API answered {StatusCode}", (int)answer.Status);
                    return Failed<T>();
            }
        }
        catch (Exception exception) when (exception is NoAnswerException or OperationCanceledException)
        {
            // A network error or a time-out: maybe offline. A JsonException is a server bug, not offline.
            status.ReportFailedCall();
            logger.LogWarning(exception, "The API could not be reached");
            return Failed<T>();
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "The API's answer could not be read");
            return Failed<T>();
        }
    }

    public static ApiResult<T> Failed<T>() => new(ApiOutcome.Failed, default, []);

    /// <summary>The broken rules of a 400 with a validation problem body, or none for another body.</summary>
    public static IReadOnlyList<RuleError> ReadErrors(ApiAnswer answer)
    {
        try
        {
            var body = answer.Read(RSipeJsonContext.Default.ValidationProblemBody);
            return body?.Errors is null
                ? []
                : body.Errors
                    .SelectMany(pair => pair.Value.Select(rule => (Field: pair.Key, Rule: rule)))
                    .Select(error => new RuleError(error.Field, Enum.TryParse<RecipeRule>(error.Rule, out var rule) ? rule : RecipeRule.UnknownValue))
                    .ToArray();
        }
        catch (JsonException)
        {
            return [];
        }
    }

    /// <summary>
    /// The result for a status that has a meaning of its own on every call (sign-in needed, no rights,
    /// not found, conflict, body too large, too many calls, unavailable), or null for any other status.
    /// </summary>
    public static ApiResult<T>? OfStatus<T>(HttpStatusCode status, TimeSpan? retryAfter) => status switch
    {
        HttpStatusCode.RequestEntityTooLarge => new(ApiOutcome.TooLarge, default, []),
        HttpStatusCode.Unauthorized => new(ApiOutcome.SignedOut, default, []),
        HttpStatusCode.Forbidden => new(ApiOutcome.Forbidden, default, []),
        HttpStatusCode.NotFound => new(ApiOutcome.NotFound, default, []),
        HttpStatusCode.Conflict => new(ApiOutcome.Conflict, default, []),
        HttpStatusCode.TooManyRequests => new(ApiOutcome.TooMany, default, [], retryAfter),
        HttpStatusCode.ServiceUnavailable => new(ApiOutcome.Unavailable, default, []),
        _ => null,
    };
}

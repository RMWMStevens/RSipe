using System.Globalization;
using System.Net.Http.Json;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Import;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the import API. Scoped like the HttpClient it uses. Photos and pasted text go to the AI.
/// </summary>
public sealed class ImportApi(HttpClient http, ILogger<ImportApi> logger, ApiStatus status, KeptIngredients kept)
{
    /// <summary>
    /// Asks the server to read the recipe of the page at <paramref name="url"/>. The outcome is Ok with
    /// the recipe, Invalid with the reason there is none, SignedOut (401), TooMany (429) or Failed.
    /// </summary>
    public Task<ApiResult<LinkImportAnswer>> LinkAsync(string url) =>
        ApiCall.SendAsync(
            () => http.PostAsync(ImportPaths.Link, JsonContent.Create(new LinkImportRequest(url), RSipeJsonContext.Default.LinkImportRequest)),
            RSipeJsonContext.Default.LinkImportAnswer,
            response => ReadReasonAsync(response, RSipeJsonContext.Default.LinkImportAnswer, answer => answer.Reason is not null),
            logger, status);

    /// <summary>
    /// The grams in a cup of each ingredient that has a value, for turning a cup into grams. Without a connection, or with
    /// no answer, they are the ones kept on this device.
    /// </summary>
    public Task<ApiResult<GramsPerCup[]>> GramsPerCupAsync() => KeptIngredients.ThroughAsync(
        status,
        () => ApiCall.SendAsync(
            () => http.GetAsync(ImportPaths.GramsPerCup),
            RSipeJsonContext.Default.GramsPerCupArray,
            _ => Task.FromResult(ApiCall.Failed<GramsPerCup[]>()),
            logger, status),
        () => kept.Grams,
        kept.Keep);

    /// <summary>
    /// Asks the server to read pasted text with the AI, with the picked language (null for the automatic choice). The server starts
    /// a job that reads the text in the background (<see cref="ImportJobApi"/>): the answer is the job's id, or the refusal (Invalid
    /// with the reason, SignedOut, TooMany), or the recipe of a server that still reads during the call. Without a connection it is
    /// Unavailable at once, with no call, so the text is read on the device.
    /// </summary>
    public Task<TextReading> TextAsync(string text, string? language) => status.IsUnreachable
        ? Task.FromResult(new TextReading(null, new ApiResult<AiImportAnswer>(ApiOutcome.Unavailable, null, [])))
        : SendTextAsync(text, language);

    // Sends the text and reads the answer: 202 with the job's id, 200 with the recipe (a server that still reads during the call),
    // 400 with the reason, or a status with a meaning of its own.
    private async Task<TextReading> SendTextAsync(string text, string? language)
    {
        try
        {
            using var response = await http.PostAsync(
                ImportPaths.Text, JsonContent.Create(new TextImportRequest(text, language), RSipeJsonContext.Default.TextImportRequest));
            if (response.StatusCode == System.Net.HttpStatusCode.Accepted)
            {
                var started = await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.ImportJobStarted);
                return started is null
                    ? new TextReading(null, ApiCall.Failed<AiImportAnswer>())
                    : new TextReading(started.Id, null);
            }

            ApiResult<AiImportAnswer> answer = response.StatusCode switch
            {
                System.Net.HttpStatusCode.OK => await ReadOkAsync(response),
                System.Net.HttpStatusCode.BadRequest => await ReadReasonAsync(response, RSipeJsonContext.Default.AiImportAnswer, value => value.Reason is not null),
                _ => OfStatusOrFailed(response),
            };
            return new TextReading(null, answer);
        }
        catch (Exception exception) when (exception is HttpRequestException or OperationCanceledException)
        {
            // A network error or a time-out: maybe offline.
            status.ReportFailedCall();
            logger.LogWarning(exception, "The API could not be reached");
            return new TextReading(null, ApiCall.Failed<AiImportAnswer>());
        }
        catch (JsonException exception)
        {
            logger.LogWarning(exception, "The API's answer could not be read");
            return new TextReading(null, ApiCall.Failed<AiImportAnswer>());
        }
    }

    private async Task<ApiResult<AiImportAnswer>> ReadOkAsync(HttpResponseMessage response)
    {
        try
        {
            var answer = await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AiImportAnswer);
            return answer?.Recipe is null ? ApiCall.Failed<AiImportAnswer>() : new ApiResult<AiImportAnswer>(ApiOutcome.Ok, answer, []);
        }
        catch (JsonException)
        {
            return ApiCall.Failed<AiImportAnswer>();
        }
    }

    // A status with a meaning of its own on every call, or a failure, as ApiCall.SendAsync does.
    private ApiResult<AiImportAnswer> OfStatusOrFailed(HttpResponseMessage response)
    {
        if (ApiStatus.IsDown((int)response.StatusCode))
        {
            status.ReportFailedCall();
        }

        if (ApiCall.OfStatus<AiImportAnswer>(response.StatusCode, response.Headers.RetryAfter?.Delta) is { } known)
        {
            return known;
        }

        logger.LogWarning("The API answered {StatusCode}", (int)response.StatusCode);
        return ApiCall.Failed<AiImportAnswer>();
    }

    /// <summary>
    /// Sends the kept pages of a photo import, in the order of their handles (comma-separated), as one import, with the picked
    /// language (null for the automatic choice). The server starts a job that reads them with the AI (<see cref="ImportJobApi"/>).
    /// The photos are not kept anywhere. The first pick loads the module, so a start on another page loads nothing of it.
    /// </summary>
    public async Task<PhotoReading> PhotoAsync(string? language, string handles)
    {
        string reply;
        try
        {
            await PhotoScript.LoadAsync();
            reply = await PhotoScript.SendImportPhotosAsync(ImportPaths.Photo, language, handles);
        }
        catch (Exception exception) when (exception is JSException or PlatformNotSupportedException)
        {
            logger.LogWarning(exception, "The photo script could not run");
            return new PhotoReading(null, null);
        }

        if (ApiStatus.MeansOffline(reply))
        {
            status.ReportFailedCall();
        }

        return ReadPhotoReply(reply);
    }

    /// <summary>
    /// Reads the reply of <c>addImportPhotos</c> in <c>photo.js</c>: the first line is "over" when the pick held more files
    /// than the room left, else "ok"; then one line per kept photo, its handle and preview address separated by a tab.
    /// </summary>
    public static (bool Over, (string Handle, string PreviewUrl)[] Added) ReadAddedPhotos(string reply)
    {
        var lines = reply.Split('\n');
        var added = lines.Skip(1)
            .Select(line => line.Split('\t'))
            .Where(parts => parts.Length == 2)
            .Select(parts => (parts[0], parts[1]))
            .ToArray();
        return (lines.Length > 0 && lines[0] == "over", added);
    }

    /// <summary>
    /// Reads the reply of <c>sendImportPhotos</c> in <c>photo.js</c>: "!" when the browser could not read a photo, else the status,
    /// the Retry-After seconds and the body, separated by tabs.
    /// </summary>
    public static PhotoReading ReadPhotoReply(string reply)
    {
        if (reply == "!")
            return new PhotoReading(null, null);

        var parts = reply.Split('\t', 3);
        if (parts.Length < 3 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var code))
            return new PhotoReading(null, ApiCall.Failed<AiImportAnswer>());

        if (code == 202)
        {
            return ReadStarted(parts[2]) is { } started
                ? new PhotoReading(started.Id, null)
                : new PhotoReading(null, ApiCall.Failed<AiImportAnswer>());
        }

        TimeSpan? retryAfter = int.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var seconds)
            ? TimeSpan.FromSeconds(seconds)
            : null;
        var answer = code == 400 ? ReadAiAnswer(parts[2]) : null;
        ApiResult<AiImportAnswer> result = code switch
        {
            400 when answer?.Reason is not null => new(ApiOutcome.Invalid, answer, []),
            _ => ApiCall.OfStatus<AiImportAnswer>((System.Net.HttpStatusCode)code, retryAfter) ?? ApiCall.Failed<AiImportAnswer>(),
        };
        return new PhotoReading(null, result);
    }

    private static ImportJobStarted? ReadStarted(string json) => ReadJson(json, RSipeJsonContext.Default.ImportJobStarted);

    private static AiImportAnswer? ReadAiAnswer(string json) => ReadJson(json, RSipeJsonContext.Default.AiImportAnswer);

    private static T? ReadJson<T>(string json, JsonTypeInfo<T> type) where T : class
    {
        try
        {
            return JsonSerializer.Deserialize(json, type);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    // A 400 from an import call holds the reason; a 400 without one is a failure.
    internal static async Task<ApiResult<T>> ReadReasonAsync<T>(HttpResponseMessage response, JsonTypeInfo<T> type, Func<T, bool> hasReason)
        where T : class
    {
        try
        {
            var answer = await response.Content.ReadFromJsonAsync(type);
            return answer is null || !hasReason(answer) ? ApiCall.Failed<T>() : new ApiResult<T>(ApiOutcome.Invalid, answer, []);
        }
        catch (JsonException)
        {
            return ApiCall.Failed<T>();
        }
    }
}

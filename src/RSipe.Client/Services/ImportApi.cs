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
/// Calls the import API. Scoped like the HttpClient it uses. Text with headings has no call: the browser
/// parses it itself; text without headings and photos go to the AI.
/// </summary>
public sealed class ImportApi(HttpClient http, ILogger<ImportApi> logger)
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
            logger);

    /// <summary>The grams in a cup of each ingredient that has a value, for turning a cup into grams.</summary>
    public Task<ApiResult<GramsPerCup[]>> GramsPerCupAsync() =>
        ApiCall.SendAsync(
            () => http.GetAsync(ImportPaths.GramsPerCup),
            RSipeJsonContext.Default.GramsPerCupArray,
            _ => Task.FromResult(ApiCall.Failed<GramsPerCup[]>()),
            logger);

    /// <summary>
    /// Asks the server to read pasted text that has no headings with the AI. The outcome is Ok with the recipe, Invalid with the
    /// reason there is none (<see cref="AiImportReason.NotSetUp"/> when no AI is set up), SignedOut, TooMany or Failed.
    /// </summary>
    public Task<ApiResult<AiImportAnswer>> TextAsync(string text) =>
        ApiCall.SendAsync(
            () => http.PostAsync(ImportPaths.Text, JsonContent.Create(new TextImportRequest(text), RSipeJsonContext.Default.TextImportRequest)),
            RSipeJsonContext.Default.AiImportAnswer,
            response => ReadReasonAsync(response, RSipeJsonContext.Default.AiImportAnswer, answer => answer.Reason is not null),
            logger);

    /// <summary>
    /// Shrinks the one to three photos picked in the input with this id in the browser and sends them as one import. The server
    /// starts a job that reads them with the AI (<see cref="ImportJobApi"/>). The photos are not kept anywhere. The module loads
    /// here, so a start on another page loads nothing of it.
    /// </summary>
    public async Task<PhotoReading> PhotoAsync(string inputId)
    {
        string reply;
        try
        {
            await PhotoScript.LoadAsync();
            reply = await PhotoScript.ImportPhotoAsync(inputId, ImportPaths.Photo);
        }
        catch (Exception exception) when (exception is JSException or PlatformNotSupportedException)
        {
            logger.LogWarning(exception, "The photo script could not run");
            return new PhotoReading(false, false, null, null);
        }

        return ReadPhotoReply(reply);
    }

    /// <summary>
    /// Reads the reply of <c>importPhoto</c> in <c>photo.js</c>: empty when no file is picked, "+" when more than three are picked,
    /// "!" when the browser could not read a photo, else the status, the Retry-After seconds and the body, separated by tabs.
    /// </summary>
    public static PhotoReading ReadPhotoReply(string reply)
    {
        if (reply.Length == 0)
            return new PhotoReading(true, false, null, null);
        if (reply == "+")
            return new PhotoReading(false, true, null, null);
        if (reply == "!")
            return new PhotoReading(false, false, null, null);

        var parts = reply.Split('\t', 3);
        if (parts.Length < 3 || !int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var code))
            return new PhotoReading(false, false, null, ApiCall.Failed<AiImportAnswer>());

        if (code == 202)
        {
            return ReadStarted(parts[2]) is { } started
                ? new PhotoReading(false, false, started.Id, null)
                : new PhotoReading(false, false, null, ApiCall.Failed<AiImportAnswer>());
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
        return new PhotoReading(false, false, null, result);
    }

    private static ImportJobStarted? ReadStarted(string json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, RSipeJsonContext.Default.ImportJobStarted);
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static AiImportAnswer? ReadAiAnswer(string json)
    {
        try
        {
            return JsonSerializer.Deserialize(json, RSipeJsonContext.Default.AiImportAnswer);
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

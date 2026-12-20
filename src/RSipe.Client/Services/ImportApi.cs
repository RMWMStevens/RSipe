using System.Net.Http.Json;
using System.Runtime.InteropServices.JavaScript;
using System.Text.Json;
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
            ReadReasonAsync,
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
            ReadAiReasonAsync,
            logger);

    /// <summary>
    /// Shrinks the photo picked in the input with this id in the browser and has the server read it with the AI. The photo is not
    /// kept anywhere. The module loads here, so a start on another page loads nothing of it.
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
            return new PhotoReading(false, true, null);
        }

        if (reply.Length == 0)
            return new PhotoReading(true, false, null);
        if (reply == "!")
            return new PhotoReading(false, true, null);

        // "status", the Retry-After text and the body, separated by tabs.
        var parts = reply.Split('\t', 3);
        if (parts.Length < 3 || !int.TryParse(parts[0], out var code))
            return new PhotoReading(false, false, ApiCall.Failed<AiImportAnswer>());

        TimeSpan? retryAfter = int.TryParse(parts[1], out var seconds) ? TimeSpan.FromSeconds(seconds) : null;
        var answer = code is 200 or 400 ? ReadAiAnswer(parts[2]) : null;
        ApiResult<AiImportAnswer> result = code switch
        {
            200 when answer?.Recipe is not null => new(ApiOutcome.Ok, answer, []),
            400 when answer?.Reason is not null => new(ApiOutcome.Invalid, answer, []),
            _ => ApiCall.OfStatus<AiImportAnswer>((System.Net.HttpStatusCode)code, retryAfter) ?? ApiCall.Failed<AiImportAnswer>(),
        };
        return new PhotoReading(false, false, result);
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

    // A 400 from the text call holds the reason; a 400 without one is a failure.
    private static async Task<ApiResult<AiImportAnswer>> ReadAiReasonAsync(HttpResponseMessage response)
    {
        try
        {
            var answer = await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.AiImportAnswer);
            return answer?.Reason is null ? ApiCall.Failed<AiImportAnswer>() : new ApiResult<AiImportAnswer>(ApiOutcome.Invalid, answer, []);
        }
        catch (JsonException)
        {
            return ApiCall.Failed<AiImportAnswer>();
        }
    }

    // A 400 from the link call holds the reason; a 400 without one is a failure.
    private static async Task<ApiResult<LinkImportAnswer>> ReadReasonAsync(HttpResponseMessage response)
    {
        try
        {
            var answer = await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.LinkImportAnswer);
            return answer?.Reason is null ? ApiCall.Failed<LinkImportAnswer>() : new ApiResult<LinkImportAnswer>(ApiOutcome.Invalid, answer, []);
        }
        catch (JsonException)
        {
            return ApiCall.Failed<LinkImportAnswer>();
        }
    }
}

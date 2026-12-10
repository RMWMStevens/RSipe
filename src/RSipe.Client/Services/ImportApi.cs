using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Import;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the import API. Scoped like the HttpClient it uses. Text import has no call: the browser
/// parses the text itself.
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

using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Import;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the import jobs of the signed-in member, of photos and of pasted text: the list for the Home cards, the read of a done job, and the removal of
/// a done or failed one. Scoped like the HttpClient it uses. The photos go through <see cref="ImportApi.PhotoAsync"/>, the text through <see cref="ImportApi.TextAsync"/>.
/// </summary>
public sealed class ImportJobApi(HttpClient http, ILogger<ImportJobApi> logger, ApiStatus status)
{
    /// <summary>The member's jobs, newest first.</summary>
    public Task<ApiResult<ImportJobSummary[]>> ListAsync() =>
        ApiCall.SendAsync(
            () => http.GetAsync(ImportPaths.Jobs),
            RSipeJsonContext.Default.ImportJobSummaryArray,
            _ => Task.FromResult(ApiCall.Failed<ImportJobSummary[]>()),
            logger, status);

    /// <summary>
    /// What a done job read. The outcome is Ok with the recipe, Invalid with the reason of a failed job, NotFound (404) for a job
    /// that is gone, or Conflict (409) for a job that still reads.
    /// </summary>
    public Task<ApiResult<AiImportAnswer>> ReadAsync(int id) =>
        ApiCall.SendAsync(
            () => http.GetAsync(string.Format(ImportPaths.Job, id)),
            RSipeJsonContext.Default.AiImportAnswer,
            response => ImportApi.ReadReasonAsync(response, RSipeJsonContext.Default.AiImportAnswer, answer => answer.Reason is not null),
            logger, status);

    /// <summary>Removes a done or failed job. The outcome is Ok, NotFound when it is gone already, or Conflict when it still reads.</summary>
    public Task<ApiResult<bool>> RemoveAsync(int id) =>
        ApiCall.SendAsync<bool>(
            () => http.DeleteAsync(string.Format(ImportPaths.Job, id)),
            typeInfo: null,
            _ => Task.FromResult(ApiCall.Failed<bool>()),
            logger, status);
}

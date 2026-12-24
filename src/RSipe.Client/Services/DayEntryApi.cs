using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Week;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the API of the ready-to-eat items and notes on a day. Every call answers with an <see cref="ApiResult{T}"/>
/// instead of throwing. A 404 is <see cref="ApiOutcome.NotFound"/>: no such entry or item, or a plan the member is not
/// in. A 400 is <see cref="ApiOutcome.Invalid"/>. A 409 is <see cref="ApiOutcome.Conflict"/>: the plan is full. Scoped like
/// the HttpClient it uses.
/// </summary>
public sealed class DayEntryApi(HttpClient http, ILogger<DayEntryApi> logger, ApiStatus status)
{
    /// <summary>Raised when an Undo saved, so an open week page reads again.</summary>
    public event Action? Undone;

    public Task<ApiResult<DayEntry[]>> ListAsync(int? groupId, DateOnly from, DateOnly to) =>
        SendAsync(() => http.GetAsync(DayEntryPaths.Range(groupId, from, to)), RSipeJsonContext.Default.DayEntryArray);

    public Task<ApiResult<ReadyItem[]>> ReadyAsync() =>
        SendAsync(() => http.GetAsync(DayEntryPaths.Ready), RSipeJsonContext.Default.ReadyItemArray);

    public Task<ApiResult<DayEntry>> CreateAsync(DayEntryRequest request) =>
        SendAsync(() => http.PostAsync(DayEntryPaths.Entries, JsonContent.Create(request, RSipeJsonContext.Default.DayEntryRequest)), RSipeJsonContext.Default.DayEntry);

    public Task<ApiResult<DayEntry>> UpdateAsync(int id, DayEntryChange change) =>
        SendAsync(() => http.PutAsync(DayEntryPaths.Entry(id), JsonContent.Create(change, RSipeJsonContext.Default.DayEntryChange)), RSipeJsonContext.Default.DayEntry);

    public Task<ApiResult<bool>> DeleteAsync(int id) => SendAsync<bool>(() => http.DeleteAsync(DayEntryPaths.Entry(id)), null);

    public Task<ApiResult<DayEntry>> EatAsync(int id) =>
        SendAsync(() => http.PostAsync(DayEntryPaths.Eaten(id), null), RSipeJsonContext.Default.DayEntry);

    /// <summary>Undo of "Eaten"; raises <see cref="Undone"/> when it saved.</summary>
    public Task<ApiResult<DayEntry>> UneatAsync(int id) =>
        UndoAsync(() => http.DeleteAsync(DayEntryPaths.Eaten(id)));

    /// <summary>Undo of a removal; raises <see cref="Undone"/> when it saved.</summary>
    public Task<ApiResult<DayEntry>> RestoreAsync(int id) =>
        UndoAsync(() => http.PostAsync(DayEntryPaths.Restore(id), null));

    /// <summary>Undo of a new note: deletes it, and raises <see cref="Undone"/> when that saved. A note that is gone already counts as deleted.</summary>
    public async Task<ApiResult<bool>> UndoAddAsync(int id)
    {
        var result = await DeleteAsync(id);
        if (result.Outcome == ApiOutcome.NotFound)
        {
            result = new ApiResult<bool>(ApiOutcome.Ok, true, []);
        }

        if (result.IsOk)
        {
            Undone?.Invoke();
        }

        return result;
    }

    private async Task<ApiResult<DayEntry>> UndoAsync(Func<Task<HttpResponseMessage>> send)
    {
        var result = await SendAsync(send, RSipeJsonContext.Default.DayEntry);
        if (result.IsOk)
        {
            Undone?.Invoke();
        }

        return result;
    }

    // typeInfo null: the answer has no body that matters, and Ok carries true.
    private Task<ApiResult<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> send, JsonTypeInfo<T>? typeInfo) =>
        ApiCall.SendAsync(send, typeInfo, _ => Task.FromResult(new ApiResult<T>(ApiOutcome.Invalid, default, [])), logger, status);
}

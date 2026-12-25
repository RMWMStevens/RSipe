using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.AtHome;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the At home API. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing. A 404 is
/// <see cref="ApiOutcome.NotFound"/>: no such item, or a list the member may not see. A 400 is
/// <see cref="ApiOutcome.Invalid"/> with the broken rules. A 409 is <see cref="ApiOutcome.Conflict"/>: the list is full.
/// The list read falls back to the copy kept on the device (<see cref="KeptAtHome"/>, <see cref="ApiResult{T}.FromCopy"/>).
/// Scoped like the ApiClient it uses.
/// </summary>
public sealed class AtHomeApi(ApiClient http, ILogger<AtHomeApi> logger, ApiStatus status, KeptAtHome kept)
{
    /// <summary>The list is to be read again: after an Undo that put an item back, and after a Cooked save or its Undo
    /// that took packs off or put them back.</summary>
    public event Action? Restored;

    /// <summary>Raises <see cref="Restored"/>, for the calls of the Cooked sheet (<see cref="CookedApi"/>).</summary>
    public void Reread() => Restored?.Invoke();

    /// <summary>
    /// The list of the member's default group (their own without one). Without a connection, or with no answer, it is
    /// the copy kept on this device, when there is one.
    /// </summary>
    public Task<ApiResult<AtHomeList>> ListAsync()
    {
        // A sign-out while the list is on its way makes the answer out of date: it is not kept.
        var generation = kept.Generation;
        return KeptIngredients.ThroughAsync(
            status,
            () => SendAsync(() => http.GetAsync(AtHomePaths.Of(AtHomePaths.List, null)), RSipeJsonContext.Default.AtHomeList),
            () => kept.List,
            answer =>
            {
                if (generation == kept.Generation)
                {
                    kept.Keep(answer);
                }
            });
    }

    /// <summary>The days the items of the list are planned on, for the At home page.</summary>
    public Task<ApiResult<AtHomePlanned[]>> PlannedAsync() =>
        SendAsync(() => http.GetAsync(AtHomePaths.Planned), RSipeJsonContext.Default.AtHomePlannedArray);

    public Task<ApiResult<AtHomeItem>> AddAsync(int? groupId, AtHomeAddRequest request) =>
        SendAsync(
            () => http.PostAsync(AtHomePaths.Of(AtHomePaths.Items, groupId), request, RSipeJsonContext.Default.AtHomeAddRequest),
            RSipeJsonContext.Default.AtHomeItem);

    /// <summary>Puts back what a removal took and, when that saved, raises <see cref="Restored"/>.</summary>
    public async Task<ApiResult<AtHomeItem>> RestoreAsync(int? groupId, AtHomeAddRequest request)
    {
        var result = await AddAsync(groupId, request);
        if (result.IsOk)
        {
            Restored?.Invoke();
        }

        return result;
    }

    /// <summary>One pack more or less. Ok with no value: the step took the row off the list (the last pack).</summary>
    public Task<ApiResult<AtHomeItem>> StepAsync(int? groupId, int id, AtHomeStepRequest request) =>
        SendAsync(
            () => http.PostAsync(AtHomePaths.Of(AtHomePaths.Step(id), groupId), request, RSipeJsonContext.Default.AtHomeStepRequest),
            RSipeJsonContext.Default.AtHomeItem,
            noContentIsOk: true);

    public Task<ApiResult<AtHomeItem>> UpdateAsync(int? groupId, int id, AtHomeUpdateRequest request) =>
        SendAsync(
            () => http.PutAsync(AtHomePaths.Of(AtHomePaths.Item(id), groupId), request, RSipeJsonContext.Default.AtHomeUpdateRequest),
            RSipeJsonContext.Default.AtHomeItem);

    public Task<ApiResult<bool>> DeleteAsync(int? groupId, int id) =>
        SendAsync<bool>(() => http.DeleteAsync(AtHomePaths.Of(AtHomePaths.Item(id), groupId)), null);

    private Task<ApiResult<T>> SendAsync<T>(
        Func<Task<ApiAnswer>> send,
        JsonTypeInfo<T>? typeInfo,
        bool noContentIsOk = false) =>
        ApiCall.SendAsync(
            send,
            typeInfo,
            answer => new ApiResult<T>(ApiOutcome.Invalid, default, ApiCall.ReadErrors(answer)),
            logger,
            status,
            noContentIsOk: noContentIsOk);
}

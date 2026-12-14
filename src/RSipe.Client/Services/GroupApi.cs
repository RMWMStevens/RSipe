using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Groups;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the groups API. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing. A 404 is
/// <see cref="ApiOutcome.NotFound"/>: no such group, or a group the member is not in. A 400 is
/// <see cref="ApiOutcome.Invalid"/>: a name that breaks the rule, or a member who is not in RSipe any more. Scoped like the HttpClient it uses.
/// </summary>
public sealed class GroupApi(HttpClient http, ILogger<GroupApi> logger)
{
    public Task<ApiResult<GroupSummary[]>> ListAsync() =>
        SendAsync(() => http.GetAsync(GroupPaths.Groups), RSipeJsonContext.Default.GroupSummaryArray);

    public Task<ApiResult<GroupSummary>> GetAsync(int id) =>
        SendAsync(() => http.GetAsync(GroupPaths.Group(id)), RSipeJsonContext.Default.GroupSummary);

    public Task<ApiResult<GroupSummary>> CreateAsync(string name) =>
        SendAsync(() => http.PostAsync(GroupPaths.Groups, JsonContent.Create(new GroupRequest(name), RSipeJsonContext.Default.GroupRequest)), RSipeJsonContext.Default.GroupSummary);

    public Task<ApiResult<GroupSummary>> RenameAsync(int id, string name) =>
        SendAsync(() => http.PutAsync(GroupPaths.Group(id), JsonContent.Create(new GroupRequest(name), RSipeJsonContext.Default.GroupRequest)), RSipeJsonContext.Default.GroupSummary);

    public Task<ApiResult<GroupSummary>> AddMemberAsync(int id, int userId) =>
        SendAsync(() => http.PostAsync(GroupPaths.Group(id) + "/members", JsonContent.Create(new AddMemberRequest(userId), RSipeJsonContext.Default.AddMemberRequest)), RSipeJsonContext.Default.GroupSummary);

    public Task<ApiResult<bool>> RemoveMemberAsync(int id, int userId) =>
        SendAsync<bool>(() => http.DeleteAsync(GroupPaths.Member(id, userId)), null);

    public Task<ApiResult<bool>> LeaveAsync(int id) => SendAsync<bool>(() => http.DeleteAsync(GroupPaths.Mine(id)), null);

    public Task<ApiResult<bool>> DeleteAsync(int id) => SendAsync<bool>(() => http.DeleteAsync(GroupPaths.Group(id)), null);

    /// <summary>Every active member's id and name, to pick the people to add.</summary>
    public Task<ApiResult<GroupMemberName[]>> MemberNamesAsync() =>
        SendAsync(() => http.GetAsync(GroupPaths.Members), RSipeJsonContext.Default.GroupMemberNameArray);

    // typeInfo null: the answer has no body that matters, and Ok carries true.
    private Task<ApiResult<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> send, JsonTypeInfo<T>? typeInfo) =>
        ApiCall.SendAsync(send, typeInfo, _ => Task.FromResult(new ApiResult<T>(ApiOutcome.Invalid, default, [])), logger);
}

using System.Net.Http.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the groups API. Every call answers with an <see cref="ApiResult{T}"/> instead of throwing. A 404 is
/// <see cref="ApiOutcome.NotFound"/>: no such group, or a group the member is not in. A 400 is
/// <see cref="ApiOutcome.Invalid"/>: a name that breaks the rule, or a member who is not in RSipe any more. Scoped like the HttpClient it uses.
/// </summary>
public sealed class GroupApi(HttpClient http, ILogger<GroupApi> logger, ApiStatus status, KeptIngredients kept)
{
    /// <summary>What the Groups page says once: a group left or deleted on its own page, which closes with it.</summary>
    public string? SaidNext { get; set; }

    public Task<ApiResult<GroupSummary[]>> ListAsync() =>
        SendAsync(() => http.GetAsync(GroupPaths.Groups), RSipeJsonContext.Default.GroupSummaryArray);

    public Task<ApiResult<GroupSummary>> GetAsync(int id) =>
        SendAsync(() => http.GetAsync(GroupPaths.Group(id)), RSipeJsonContext.Default.GroupSummary);

    public Task<ApiResult<GroupSummary>> CreateAsync(string name) =>
        SendAsync(() => http.PostAsync(GroupPaths.Groups, JsonContent.Create(new GroupRequest(name), RSipeJsonContext.Default.GroupRequest)), RSipeJsonContext.Default.GroupSummary);

    public Task<ApiResult<GroupSummary>> RenameAsync(int id, string name) =>
        SendAsync(() => http.PutAsync(GroupPaths.Group(id), JsonContent.Create(new GroupRequest(name), RSipeJsonContext.Default.GroupRequest)), RSipeJsonContext.Default.GroupSummary);

    public Task<ApiResult<GroupSummary>> AddMemberAsync(int id, int userId) =>
        SendAsync(() => http.PostAsync(GroupPaths.MembersOf(id), JsonContent.Create(new AddMemberRequest(userId), RSipeJsonContext.Default.AddMemberRequest)), RSipeJsonContext.Default.GroupSummary);

    public Task<ApiResult<bool>> RemoveMemberAsync(int id, int userId) =>
        SendAsync<bool>(() => http.DeleteAsync(GroupPaths.Member(id, userId)), null);

    /// <summary>The groups the member is invited to and has not accepted.</summary>
    public Task<ApiResult<GroupInvitation[]>> InvitationsAsync() =>
        SendAsync(() => http.GetAsync(GroupPaths.Invitations), RSipeJsonContext.Default.GroupInvitationArray);

    /// <summary>Accepts the invite to a group. A 404 is <see cref="ApiOutcome.NotFound"/>: no such invite.</summary>
    public Task<ApiResult<GroupSummary>> AcceptAsync(int id) =>
        SendAsync(() => http.PostAsync(GroupPaths.Accept(id), content: null), RSipeJsonContext.Default.GroupSummary);

    /// <summary>The food rules of the other people of a group, as the member's checks see them.</summary>
    public Task<ApiResult<GroupFoodRulePart>> PeopleFoodRulesAsync(int id) =>
        SendAsync(() => http.GetAsync(GroupPaths.PeopleFoodRules(id)), RSipeJsonContext.Default.GroupFoodRulePart);

    /// <summary>Leaves a group, or declines the invite to it.</summary>
    public Task<ApiResult<bool>> LeaveAsync(int id) => SendAsync<bool>(() => http.DeleteAsync(GroupPaths.Mine(id)), null);

    public Task<ApiResult<bool>> DeleteAsync(int id) => SendAsync<bool>(() => http.DeleteAsync(GroupPaths.Group(id)), null);

    /// <summary>Every active member's id and name, to pick the people to add.</summary>
    public Task<ApiResult<GroupMemberName[]>> MemberNamesAsync() =>
        SendAsync(() => http.GetAsync(GroupPaths.Members), RSipeJsonContext.Default.GroupMemberNameArray);

    /// <summary>The extra food rules of a group, with no dislikes.</summary>
    public Task<ApiResult<FoodRules>> FoodRulesAsync(int id) =>
        SendAsync(() => http.GetAsync(GroupPaths.FoodRules(id)), RSipeJsonContext.Default.FoodRules);

    /// <summary>Replaces the extra food rules of a group. A 400 is <see cref="ApiOutcome.Invalid"/>.</summary>
    public Task<ApiResult<FoodRules>> SaveFoodRulesAsync(int id, GroupFoodRulesSave save) =>
        // A refused save can name a removed ingredient, so the list is asked again.
        kept.DropAfterAsync(SendAsync(() => http.PutAsync(GroupPaths.FoodRules(id), JsonContent.Create(save, RSipeJsonContext.Default.GroupFoodRulesSave)), RSipeJsonContext.Default.FoodRules));

    /// <summary>The group the member checks recipes against next to their own rules.</summary>
    public Task<ApiResult<DefaultGroup>> DefaultAsync() =>
        SendAsync(() => http.GetAsync(GroupPaths.Default), RSipeJsonContext.Default.DefaultGroup);

    /// <summary>Saves the default group, or "only my rules" for <see langword="null"/>.</summary>
    public Task<ApiResult<DefaultGroup>> SetDefaultAsync(int? id) =>
        SendAsync(() => http.PutAsync(GroupPaths.Default, JsonContent.Create(new DefaultGroup(id), RSipeJsonContext.Default.DefaultGroup)), RSipeJsonContext.Default.DefaultGroup);

    // typeInfo null: the answer has no body that matters, and Ok carries true.
    private Task<ApiResult<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> send, JsonTypeInfo<T>? typeInfo) =>
        ApiCall.SendAsync(send, typeInfo, async response => new ApiResult<T>(ApiOutcome.Invalid, default, await ApiCall.ReadErrorsAsync(response)), logger, status);
}

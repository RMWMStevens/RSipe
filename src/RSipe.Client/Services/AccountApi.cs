using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Accounts;
using RSipe.Lib.Food;
using RSipe.Lib.Groups;

namespace RSipe.Client.Services;

/// <summary>
/// Calls the login, account and People API. Every call answers with an <see cref="ApiResult{T}"/>
/// instead of throwing. Scoped like the ApiClient it uses.
/// </summary>
public sealed class AccountApi(ApiClient http, ILogger<AccountApi> logger, EatingCalls eating, ApiStatus status, KeptIngredients kept)
{
    /// <summary>How long <see cref="MeAsync"/> waits for an answer: the limit of the health check, under the ApiClient's 30 seconds.</summary>
    public TimeSpan MeTimeout { get; init; } = ApiStatus.RequestTimeout;

    /// <summary>Who is signed in. With no answer within <see cref="MeTimeout"/> the result is <see cref="ApiOutcome.Failed"/>.</summary>
    public async Task<ApiResult<Me>> MeAsync()
    {
        using var timeout = new CancellationTokenSource(MeTimeout);
        return await SendAsync(() => http.GetAsync(AccountPaths.Me, timeout.Token), RSipeJsonContext.Default.Me);
    }

    /// <summary>
    /// Asks for a code. Ok carries the request id, for <see cref="CodeMailFailedAsync"/>.
    /// <paramref name="failedRequestId"/>: see <see cref="CodeRequest"/>.
    /// </summary>
    public Task<ApiResult<CodeAccepted>> AskCodeAsync(string email, MailLanguage language, string? failedRequestId = null) =>
        SendAsync(
            () => http.PostAsync(AccountPaths.Code, new CodeRequest(email, language, failedRequestId), RSipeJsonContext.Default.CodeRequest),
            RSipeJsonContext.Default.CodeAccepted);

    /// <summary>Asks whether the mail of a code request failed.</summary>
    public Task<ApiResult<CodeMailAnswer>> CodeMailFailedAsync(string requestId) =>
        SendAsync(() => http.GetAsync(AccountPaths.CodeStatus(requestId)), RSipeJsonContext.Default.CodeMailAnswer);

    public Task<ApiResult<Me>> VerifyAsync(string email, string code, MailLanguage language) =>
        SendAsync(() => http.PostAsync(AccountPaths.Verify, new VerifyRequest(email, code, language), RSipeJsonContext.Default.VerifyRequest), RSipeJsonContext.Default.Me);

    public Task<ApiResult<bool>> SignOutAsync() => SendAsync<bool>(() => http.PostAsync(AccountPaths.SignOut), null);

    public Task<ApiResult<bool>> SignOutEverywhereAsync() => SendAsync<bool>(() => http.PostAsync(AccountPaths.SignOutEverywhere), null);

    public Task<ApiResult<bool>> LeaveAsync() => SendAsync<bool>(() => http.DeleteAsync(AccountPaths.Me), null);

    public Task<ApiResult<PeopleList>> PeopleAsync() => SendAsync(() => http.GetAsync(AccountPaths.People), RSipeJsonContext.Default.PeopleList);

    public Task<ApiResult<InviteSummary>> InviteAsync(InviteRequest invite) =>
        SendAsync(() => http.PostAsync(AccountPaths.Invites, invite, RSipeJsonContext.Default.InviteRequest), RSipeJsonContext.Default.InviteSummary);

    public Task<ApiResult<InviteSummary>> SendAgainAsync(int inviteId) =>
        SendAsync(() => http.PostAsync(AccountPaths.SendInvite(inviteId)), RSipeJsonContext.Default.InviteSummary);

    public Task<ApiResult<bool>> WithdrawAsync(int inviteId) => SendAsync<bool>(() => http.DeleteAsync(AccountPaths.Invite(inviteId)), null);

    public Task<ApiResult<bool>> RemoveAsync(int userId) => SendAsync<bool>(() => http.DeleteAsync(AccountPaths.Member(userId)), null);

    public Task<ApiResult<InviteSummary>> ApproveJoinRequestAsync(int requestId) =>
        SendAsync(() => http.PostAsync(AccountPaths.ApproveJoinRequest(requestId)), RSipeJsonContext.Default.InviteSummary);

    public Task<ApiResult<bool>> DeclineJoinRequestAsync(int requestId) =>
        SendAsync<bool>(() => http.DeleteAsync(AccountPaths.JoinRequest(requestId)), null);

    /// <summary>The caller's food rules and the part of the others eating (without a pick, the default group), for the checks.</summary>
    public Task<ApiResult<CheckedFoodRules>> CheckedFoodRulesAsync() =>
        eating.SendAsync(pick =>
            SendAsync(() => http.GetAsync(FoodRulePaths.CheckedFoodRules + EatingPick.AddTo("", pick)), RSipeJsonContext.Default.CheckedFoodRules));

    /// <summary>Replaces the caller's food rules. A 400 is <see cref="ApiOutcome.Invalid"/>.</summary>
    public Task<ApiResult<FoodRules>> SaveFoodRulesAsync(FoodRulesSave save) =>
        // A refused save can name a removed ingredient, so the list is asked again.
        kept.DropAfterAsync(SendAsync(() => http.PutAsync(FoodRulePaths.FoodRules, save, RSipeJsonContext.Default.FoodRulesSave), RSipeJsonContext.Default.FoodRules));

    // typeInfo null: the answer has no body that matters, and Ok carries true.
    private Task<ApiResult<T>> SendAsync<T>(Func<Task<ApiAnswer>> send, JsonTypeInfo<T>? typeInfo) =>
        ApiCall.SendAsync(send, typeInfo, answer => new ApiResult<T>(ApiOutcome.Invalid, default, [], Failure: ReadFailure(answer)), logger, status);

    // Only a sign-in answers 400 with a SignInFailure; other 400s are problem details.
    private static SignInFailure? ReadFailure(ApiAnswer answer)
    {
        if (answer.MediaType != "application/json")
            return null;

        try
        {
            return answer.Read(RSipeJsonContext.Default.SignInFailure);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

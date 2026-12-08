using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Microsoft.Extensions.Logging;
using RSipe.Lib;
using RSipe.Lib.Accounts;

namespace RSipe.Client.Services;

/// <summary>How a call to the login API ended.</summary>
public enum AccountOutcome
{
    Ok,

    /// <summary>401: nobody is signed in.</summary>
    SignedOut,

    /// <summary>403: only an admin may do this.</summary>
    NotAdmin,

    /// <summary>404: no such invite or member, or, for <c>/api/v1/me</c>, the login is off.</summary>
    NotFound,

    /// <summary>409: the address is a member or has an open invite already.</summary>
    Conflict,

    /// <summary>400: the input is not valid, or the sign-in failed (<see cref="AccountResult{T}.Failure"/>).</summary>
    Invalid,

    /// <summary>429: a limit is reached; <see cref="AccountResult{T}.RetryAfter"/> says for how long.</summary>
    TooMany,

    /// <summary>503: the mail could not be sent.</summary>
    MailFailed,

    /// <summary>No answer, or an answer the app can't read.</summary>
    Failed,
}

public sealed record AccountResult<T>(AccountOutcome Outcome, T? Value, TimeSpan? RetryAfter = null, SignInFailure? Failure = null)
{
    public bool IsOk => Outcome == AccountOutcome.Ok;
}

/// <summary>
/// Calls the login, account and People API. Every call answers with an <see cref="AccountResult{T}"/>
/// instead of throwing. Scoped like the HttpClient it uses.
/// </summary>
public sealed class AccountApi(HttpClient http, ILogger<AccountApi> logger)
{
    public Task<AccountResult<Me>> MeAsync() => SendAsync(() => http.GetAsync(AccountPaths.Me), RSipeJsonContext.Default.Me);

    public Task<AccountResult<bool>> AskCodeAsync(string email, MailLanguage language) =>
        SendAsync<bool>(() => http.PostAsync(AccountPaths.Code, JsonContent.Create(new CodeRequest(email, language), RSipeJsonContext.Default.CodeRequest)), null);

    public Task<AccountResult<Me>> VerifyAsync(string email, string code, MailLanguage language) =>
        SendAsync(() => http.PostAsync(AccountPaths.Verify, JsonContent.Create(new VerifyRequest(email, code, language), RSipeJsonContext.Default.VerifyRequest)), RSipeJsonContext.Default.Me);

    public Task<AccountResult<bool>> SignOutAsync() => SendAsync<bool>(() => http.PostAsync(AccountPaths.SignOut, content: null), null);

    public Task<AccountResult<bool>> SignOutEverywhereAsync() => SendAsync<bool>(() => http.PostAsync(AccountPaths.SignOutEverywhere, content: null), null);

    public Task<AccountResult<bool>> LeaveAsync() => SendAsync<bool>(() => http.DeleteAsync(AccountPaths.Me), null);

    public Task<AccountResult<PeopleList>> PeopleAsync() => SendAsync(() => http.GetAsync(AccountPaths.People), RSipeJsonContext.Default.PeopleList);

    public Task<AccountResult<InviteSummary>> InviteAsync(InviteRequest invite) =>
        SendAsync(() => http.PostAsync(AccountPaths.Invites, JsonContent.Create(invite, RSipeJsonContext.Default.InviteRequest)), RSipeJsonContext.Default.InviteSummary);

    public Task<AccountResult<InviteSummary>> SendAgainAsync(int inviteId) =>
        SendAsync(() => http.PostAsync(AccountPaths.SendInvite(inviteId), content: null), RSipeJsonContext.Default.InviteSummary);

    public Task<AccountResult<bool>> WithdrawAsync(int inviteId) => SendAsync<bool>(() => http.DeleteAsync(AccountPaths.Invite(inviteId)), null);

    public Task<AccountResult<bool>> RemoveAsync(int userId) => SendAsync<bool>(() => http.DeleteAsync(AccountPaths.Member(userId)), null);

    // typeInfo null: the answer has no body that matters, and Ok carries true.
    private async Task<AccountResult<T>> SendAsync<T>(Func<Task<HttpResponseMessage>> send, JsonTypeInfo<T>? typeInfo)
    {
        try
        {
            using var response = await send();
            switch (response.StatusCode)
            {
                case HttpStatusCode.OK or HttpStatusCode.Created or HttpStatusCode.Accepted or HttpStatusCode.NoContent:
                    if (typeInfo is null)
                        return new(AccountOutcome.Ok, (T)(object)true);
                    var value = await response.Content.ReadFromJsonAsync(typeInfo);
                    return value is null ? new(AccountOutcome.Failed, default) : new(AccountOutcome.Ok, value);
                case HttpStatusCode.BadRequest:
                    return new(AccountOutcome.Invalid, default, Failure: await ReadFailureAsync(response));
                case HttpStatusCode.Unauthorized:
                    return new(AccountOutcome.SignedOut, default);
                case HttpStatusCode.Forbidden:
                    return new(AccountOutcome.NotAdmin, default);
                case HttpStatusCode.NotFound:
                    return new(AccountOutcome.NotFound, default);
                case HttpStatusCode.Conflict:
                    return new(AccountOutcome.Conflict, default);
                case HttpStatusCode.TooManyRequests:
                    return new(AccountOutcome.TooMany, default, response.Headers.RetryAfter?.Delta);
                case HttpStatusCode.ServiceUnavailable:
                    return new(AccountOutcome.MailFailed, default);
                default:
                    logger.LogWarning("The login API answered {StatusCode}", (int)response.StatusCode);
                    return new(AccountOutcome.Failed, default);
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or TaskCanceledException)
        {
            logger.LogWarning(exception, "The login API could not be reached");
            return new(AccountOutcome.Failed, default);
        }
    }

    // Only a sign-in answers 400 with a SignInFailure; other 400s are problem details.
    private static async Task<SignInFailure?> ReadFailureAsync(HttpResponseMessage response)
    {
        if (response.Content.Headers.ContentType?.MediaType != "application/json")
            return null;

        try
        {
            return await response.Content.ReadFromJsonAsync(RSipeJsonContext.Default.SignInFailure);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

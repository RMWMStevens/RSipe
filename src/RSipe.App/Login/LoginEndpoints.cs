using System.Diagnostics;
using Microsoft.Net.Http.Headers;
using RSipe.App.Hosting;
using RSipe.App.JoinRequests;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Accounts;

namespace RSipe.App.Login;

/// <summary>
/// The login API: asking for a code, asking whether its mail failed, and signing in with it (open to anyone), the signed-in member's
/// account, and the admin's People page. Mapped only while <c>Login:Enabled</c> is on, and with it the request to join
/// (<see cref="JoinRequestEndpoints"/>). The endpoints read the body, call <see cref="SignInOrchestrator"/>,
/// <see cref="AccountOrchestrator"/> or <see cref="JoinRequestOrchestrator"/>, and turn the outcome into a status code
/// and the session cookie.
/// </summary>
public static class LoginEndpoints
{
    private const string LogCategory = "RSipe.App.Login";

    public static IEndpointRouteBuilder MapLoginEndpoints(this WebApplication app)
    {
        if (!LoginSetup.IsEnabled(app.Configuration))
            return app;

        var open = app.MapGroup("").AddEndpointFilter<JsonOnlyFilter>();
        open.MapPost(AccountPaths.Code, RequestCodeAsync);
        open.MapGet(AccountPaths.CodeStatusRoute, CodeStatus);
        open.MapPost(AccountPaths.Verify, VerifyAsync);

        var member = app.MapGroup("").AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        member.MapPost(AccountPaths.SignOut, SignOutAsync);
        member.MapPost(AccountPaths.SignOutEverywhere, SignOutEverywhereAsync);
        member.MapGet(AccountPaths.Me, MeAsync);
        member.MapDelete(AccountPaths.Me, LeaveAsync);

        var admin = app.MapGroup(AccountPaths.People)
            .AddEndpointFilter<RequireMemberFilter>()
            .AddEndpointFilter<RequireAdminFilter>()
            .AddEndpointFilter<JsonOnlyFilter>();
        admin.MapGet("", PeopleAsync);
        admin.MapPost("invites", InviteAsync);
        admin.MapPost("invites/{id:int}/send", SendAgainAsync);
        admin.MapDelete("invites/{id:int}", WithdrawAsync);
        admin.MapDelete("members/{id:int}", RemoveMemberAsync);
        admin.MapPost("requests/{id:int}/approve", ApproveJoinRequestAsync);
        admin.MapDelete("requests/{id:int}", DeclineJoinRequestAsync);
        open.MapJoinRequests();

        return app;
    }

    // 202 with a random request id for every address. Over a limit: 429 with Retry-After.
    private static async Task<IResult> RequestCodeAsync(
        HttpContext context, SignInOrchestrator signIn, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.CodeRequest, cancellationToken);
        if (request is null || !EmailAddress.IsValid(request.Email?.Trim()) || !Enum.IsDefined(request.Language))
            return Invalid(loggers, "code request");

        var outcome = await signIn.RequestCodeAsync(
            EmailAddress.Normalize(request.Email!), request.Language, request.FailedRequestId, RequestInfo.ClientKey(context), cancellationToken);
        return outcome.RetryAfter is { } wait
            ? TooMany(context, wait)
            : TypedResults.Json(new CodeAccepted(outcome.RequestId!), RSipeJsonContext.Default.CodeAccepted, statusCode: StatusCodes.Status202Accepted);
    }

    // Answers only whether the mail of this request failed. A mail that went, a stranger's request
    // and an id nobody knows all answer false, so the answer shows nothing about who is a member.
    private static IResult CodeStatus(string id, FailedCodeMails failedMails) =>
        TypedResults.Json(new CodeMailAnswer(failedMails.IsFailed(id)), RSipeJsonContext.Default.CodeMailAnswer);

    private static async Task<IResult> VerifyAsync(
        HttpContext context, SignInOrchestrator signIn, Sessions sessions, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.VerifyRequest, cancellationToken);
        if (request is null || !EmailAddress.IsValid(request.Email?.Trim()) || !SignInRules.IsValidCode(request.Code) || !Enum.IsDefined(request.Language))
            return Invalid(loggers, "sign-in");

        var outcome = await signIn.VerifyAsync(EmailAddress.Normalize(request.Email!), request.Code, request.Language, RequestInfo.ClientKey(context), cancellationToken);
        if (outcome.RetryAfter is { } wait)
            return TooMany(context, wait);
        if (outcome.Me is not { } me)
            return TypedResults.Json(outcome.Failure!, RSipeJsonContext.Default.SignInFailure, statusCode: StatusCodes.Status400BadRequest);

        // The session this browser had ends with the new one, so its old token stops working.
        if (Members.SessionIdOf(context.User) is { } previous)
        {
            await sessions.EndAsync(previous, cancellationToken);
        }

        // A use of the old session on this call may have set its cookie again: only the new one goes out.
        context.Response.Headers.Remove(HeaderNames.SetCookie);
        Sessions.SetCookie(context.Response, outcome.Token!);
        return TypedResults.Json(me, RSipeJsonContext.Default.Me);
    }

    private static async Task<IResult> SignOutAsync(HttpContext context, Sessions sessions, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        if (Members.SessionIdOf(context.User) is { } sessionId)
        {
            await sessions.EndAsync(sessionId, cancellationToken);
        }

        SignedOut(context);
        loggers.CreateLogger(LogCategory).LogInformation("User {UserId} signed out", Members.Id(context.User));
        return TypedResults.NoContent();
    }

    private static async Task<IResult> SignOutEverywhereAsync(HttpContext context, Sessions sessions, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var userId = Members.Id(context.User);
        var ended = await sessions.EndAllAsync(userId, cancellationToken);
        SignedOut(context);
        loggers.CreateLogger(LogCategory).LogInformation("User {UserId} signed out on all devices: {Sessions} sessions ended", userId, ended);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> MeAsync(HttpContext context, AccountOrchestrator accounts, CancellationToken cancellationToken) =>
        await accounts.MeAsync(Members.Id(context.User), cancellationToken) is { } me
            ? TypedResults.Json(me, RSipeJsonContext.Default.Me)
            : TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized);

    private static async Task<IResult> LeaveAsync(HttpContext context, AccountOrchestrator accounts, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var userId = Members.Id(context.User);
        await accounts.RemoveAsync(userId, cancellationToken);
        SignedOut(context);
        loggers.CreateLogger(LogCategory).LogInformation("User {UserId} deleted their account", userId);
        return TypedResults.NoContent();
    }

    // For the member who signed out or left: the cookie goes, and the browser drops its HTTP cache, which holds the
    // photos they saw for a year (docs/features/photos.md). It leaves the app's own offline files alone.
    private static void SignedOut(HttpContext context)
    {
        Sessions.ClearCookie(context.Response);
        context.Response.Headers["Clear-Site-Data"] = "\"cache\"";
    }

    private static async Task<IResult> PeopleAsync(AccountOrchestrator accounts, CancellationToken cancellationToken) =>
        TypedResults.Json(await accounts.PeopleAsync(cancellationToken), RSipeJsonContext.Default.PeopleList);

    private static async Task<IResult> InviteAsync(
        HttpContext context, AccountOrchestrator accounts, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.InviteRequest, cancellationToken);
        if (request is null || !SignInRules.IsValidName(request.Name?.Trim()) || !EmailAddress.IsValid(request.Email?.Trim()) || !Enum.IsDefined(request.Language))
            return Invalid(loggers, "invite");

        var result = await accounts.InviteAsync(Members.Id(context.User), request, RequestInfo.SiteUrl(context.Request), cancellationToken);
        return Respond(context, result, StatusCodes.Status201Created);
    }

    private static async Task<IResult> SendAgainAsync(int id, HttpContext context, AccountOrchestrator accounts, CancellationToken cancellationToken) =>
        Respond(context, await accounts.SendAgainAsync(id, Members.Id(context.User), RequestInfo.SiteUrl(context.Request), cancellationToken), StatusCodes.Status200OK);

    private static async Task<IResult> WithdrawAsync(int id, HttpContext context, AccountOrchestrator accounts, CancellationToken cancellationToken) =>
        await accounts.WithdrawAsync(id, Members.Id(context.User), cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static async Task<IResult> RemoveMemberAsync(
        int id, HttpContext context, AccountOrchestrator accounts, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var adminId = Members.Id(context.User);
        if (id == adminId)
            return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Use \"Delete my account\" to leave.");
        if (!await accounts.RemoveAsync(id, cancellationToken))
            return TypedResults.NotFound();

        loggers.CreateLogger(LogCategory).LogInformation("User {UserId} removed by admin {AdminId}", id, adminId);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> ApproveJoinRequestAsync(int id, HttpContext context, JoinRequestOrchestrator requests, CancellationToken cancellationToken) =>
        Respond(context, await requests.ApproveAsync(id, Members.Id(context.User), RequestInfo.SiteUrl(context.Request), cancellationToken), StatusCodes.Status200OK);

    private static async Task<IResult> DeclineJoinRequestAsync(int id, HttpContext context, JoinRequestOrchestrator requests, CancellationToken cancellationToken) =>
        await requests.DeclineAsync(id, Members.Id(context.User), cancellationToken) ? TypedResults.NoContent() : TypedResults.NotFound();

    private static IResult Respond(HttpContext context, InviteResult result, int okStatus) => result.Outcome switch
    {
        InviteOutcome.Sent => TypedResults.Json(result.Invite!, RSipeJsonContext.Default.InviteSummary, statusCode: okStatus),
        InviteOutcome.AlreadyMember => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "This address is a member already."),
        InviteOutcome.AlreadyInvited => TypedResults.Problem(statusCode: StatusCodes.Status409Conflict, title: "This address has an open invite: send it again instead."),
        InviteOutcome.NotFound => TypedResults.NotFound(),
        InviteOutcome.MailsUsedUp => TooMany(context, result.RetryAfter!.Value),
        InviteOutcome.MailFailed => TypedResults.Problem(statusCode: StatusCodes.Status503ServiceUnavailable, title: "The mail could not be sent. The invite is saved: send it again later."),
        _ => throw new UnreachableException($"No answer for the invite outcome {result.Outcome}."),
    };

    internal static IResult TooMany(HttpContext context, TimeSpan wait)
    {
        RequestInfo.SetRetryAfter(context, wait);
        return TypedResults.Problem(statusCode: StatusCodes.Status429TooManyRequests);
    }

    private static IResult Invalid(ILoggerFactory loggers, string what)
    {
        loggers.CreateLogger(LogCategory).LogInformation("Body rejected: not a valid {What} in JSON", what);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: $"The body is not a valid {what} in JSON.");
    }
}

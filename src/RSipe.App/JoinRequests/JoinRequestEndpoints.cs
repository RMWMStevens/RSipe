using RSipe.App.Hosting;
using RSipe.App.Login;
using RSipe.Lib;
using RSipe.Lib.Accounts;

namespace RSipe.App.JoinRequests;

/// <summary>
/// <c>POST /api/v1/join-requests</c>, open to anyone: the form on the landing page. Every valid request gets 202 without
/// content, also one for a member, an open invite, an address that asked already or one whose check question matches no
/// member, and one with the hidden field filled, so the answer never shows who is a member. No log line holds what was
/// typed. Docs: docs/features/join-requests.md.
/// </summary>
public static class JoinRequestEndpoints
{
    /// <summary>The requests one client address may send in 24 hours.</summary>
    public const int PerClient = 3;

    /// <summary>The requests all clients together may send in 24 hours.</summary>
    public const int Total = 20;

    private const string LogCategory = "RSipe.App.JoinRequests";

    private static readonly TimeSpan Day = TimeSpan.FromDays(1);

    public static IEndpointRouteBuilder MapJoinRequests(this IEndpointRouteBuilder open)
    {
        open.MapPost(AccountPaths.JoinRequests, SendAsync);
        return open;
    }

    private static async Task<IResult> SendAsync(
        HttpContext context, JoinRequestOrchestrator requests, RequestLimits limits, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.JoinRequestRequest, cancellationToken);
        if (request is null)
            return Refused(loggers, new JoinRefusal("body"));

        var (fields, refusal) = JoinRequestRules.Read(request);
        if (refusal is not null)
            return Refused(loggers, refusal);

        // Only a script that fills every field reaches this: it gets the answer of a request that worked.
        if (!string.IsNullOrEmpty(request.Website))
            return TypedResults.StatusCode(StatusCodes.Status202Accepted);

        var client = "join:" + RequestInfo.ClientKey(context);
        const string All = "join-all";
        // Both are asked before either counts, so a refusal by one does not use up the other.
        if ((limits.WaitFor(client, PerClient, Day) ?? limits.WaitFor(All, Total, Day)
            ?? limits.TryCount(client, PerClient, Day) ?? limits.TryCount(All, Total, Day)) is { } wait)
        {
            loggers.CreateLogger(LogCategory).LogInformation("Join request refused: over the day's limit");
            return LoginEndpoints.TooMany(context, wait);
        }

        await requests.SubmitAsync(fields!, cancellationToken);
        return TypedResults.StatusCode(StatusCodes.Status202Accepted);
    }

    private static IResult Refused(ILoggerFactory loggers, JoinRefusal refusal)
    {
        loggers.CreateLogger(LogCategory).LogInformation("Join request refused: the {Field} is not valid", refusal.Field);
        return TypedResults.Json(refusal, RSipeJsonContext.Default.JoinRefusal, statusCode: StatusCodes.Status400BadRequest);
    }
}

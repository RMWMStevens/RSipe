using RSipe.App.Hosting;
using RSipe.App.Security;
using RSipe.Lib;
using RSipe.Lib.Push;

namespace RSipe.App.Push;

/// <summary>
/// The Web Push API under <c>/api/v1/push</c>, for the freezer reminders, the notices of group invitations and join
/// requests, and the push of a photo import. Every call needs a signed-in member, and a subscription belongs to the session of the call, so one device
/// can't change another's. No log line holds the push address or a key.
/// </summary>
public static class PushEndpoints
{
    private const string LogCategory = "RSipe.App.Push";

    public static IEndpointRouteBuilder MapPushEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet(PushPaths.Key, KeyAsync).AddEndpointFilter<RequireMemberFilter>();

        var subscription = endpoints.MapGroup(PushPaths.Subscription).AddEndpointFilter<RequireMemberFilter>().AddEndpointFilter<JsonOnlyFilter>();
        subscription.MapPut("", SaveAsync);
        subscription.MapDelete("", DeleteAsync);
        return endpoints;
    }

    private static async Task<IResult> KeyAsync(PushOrchestrator push, CancellationToken cancellationToken)
    {
        var keys = await push.KeysAsync(cancellationToken);
        return TypedResults.Json(new PushKeyAnswer(keys.PublicKey), RSipeJsonContext.Default.PushKeyAnswer);
    }

    private static async Task<IResult> SaveAsync(HttpContext context, PushOrchestrator push, ILoggerFactory loggers, CancellationToken cancellationToken)
    {
        var request = await JsonBody.ReadAsync(context.Request, RSipeJsonContext.Default.PushSubscriptionRequest, cancellationToken);
        if (request is null)
        {
            return Refused(loggers, "body");
        }

        if (PushRules.Problem(request) is { } problem)
        {
            return Refused(loggers, problem);
        }

        // The Development sign-in has no session.
        if (Members.SessionIdOf(context.User) is not { } session)
        {
            return Refused(loggers, "session");
        }

        await push.SaveAsync(session, request, cancellationToken);
        return TypedResults.NoContent();
    }

    private static async Task<IResult> DeleteAsync(HttpContext context, PushOrchestrator push, CancellationToken cancellationToken)
    {
        if (Members.SessionIdOf(context.User) is { } session)
        {
            await push.RemoveAsync(session, cancellationToken);
        }

        return TypedResults.NoContent();
    }

    private static IResult Refused(ILoggerFactory loggers, string problem)
    {
        loggers.CreateLogger(LogCategory).LogWarning("Push subscription rejected: the {Problem} is not valid", problem);
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The " + problem + " is not valid.");
    }
}

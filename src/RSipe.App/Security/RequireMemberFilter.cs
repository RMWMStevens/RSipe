namespace RSipe.App.Security;

/// <summary>
/// Answers 401 to a call without a signed-in member. Each group of member-only endpoints gets it,
/// so a new endpoint in the group can't forget the check.
/// </summary>
/// <remarks>
/// A filter instead of ASP.NET Core authorization: while <c>Login:Enabled</c> is off, Production has
/// no authentication scheme, and authorization without a challenge scheme throws instead of
/// answering 401. A call without a session is normal (the app asks <c>/api/v1/me</c> at every
/// start), so the log line is Information, not Warning.
/// </remarks>
public sealed class RequireMemberFilter(ILogger<RequireMemberFilter> logger) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        if (Members.IdOf(context.HttpContext.User) is not null)
            return next(context);

        // The route template, not the path as sent, so the log holds no text from the caller.
        var route = (context.HttpContext.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
        logger.LogInformation("{Method} {Route} refused: no signed-in member", context.HttpContext.Request.Method, route);
        return ValueTask.FromResult<object?>(TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized));
    }
}

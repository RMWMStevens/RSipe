using System.Security.Claims;
using RSipe.Lib.Accounts;

namespace RSipe.App.Security;

/// <summary>
/// Answers 403 to a signed-in member who is not an admin. Goes after <see cref="RequireMemberFilter"/>,
/// which answers 401 to a call without a member.
/// </summary>
public sealed class RequireAdminFilter(ILogger<RequireAdminFilter> logger) : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        var user = context.HttpContext.User;
        if (user.IsInRole(nameof(UserRole.Admin)))
            return next(context);

        var route = (context.HttpContext.GetEndpoint() as RouteEndpoint)?.RoutePattern.RawText;
        logger.LogWarning("{Method} {Route} refused: user {UserId} is not an admin", context.HttpContext.Request.Method, route, user.FindFirstValue(ClaimTypes.NameIdentifier));
        return ValueTask.FromResult<object?>(TypedResults.Problem(statusCode: StatusCodes.Status403Forbidden));
    }
}

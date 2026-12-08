using System.Globalization;
using System.Security.Claims;

namespace RSipe.App.Security;

/// <summary>Who is calling: the signed-in member's user id, from the claims a sign-in sets.</summary>
public static class Members
{
    /// <summary>Returns the caller's user id, or <see langword="null"/> when nobody is signed in.</summary>
    public static int? IdOf(ClaimsPrincipal user)
    {
        ArgumentNullException.ThrowIfNull(user);
        var value = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return int.TryParse(value, NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;
    }

    /// <summary>
    /// Returns the caller's user id, for an endpoint behind <see cref="RequireMemberFilter"/>, which
    /// lets only a signed-in member through.
    /// </summary>
    public static int Id(ClaimsPrincipal user) =>
        IdOf(user) ?? throw new InvalidOperationException("No signed-in member: put this endpoint behind RequireMemberFilter.");
}

/// <summary>
/// Answers 401 to a call without a signed-in member. Each group of member-only endpoints gets it,
/// so a new endpoint in the group can't forget the check.
/// </summary>
/// <remarks>
/// A filter instead of ASP.NET Core authorization: until login ships, Production has no
/// authentication scheme, and authorization without a challenge scheme throws instead of answering 401.
/// </remarks>
public sealed class RequireMemberFilter : IEndpointFilter
{
    public ValueTask<object?> InvokeAsync(EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(next);

        return Members.IdOf(context.HttpContext.User) is null
            ? ValueTask.FromResult<object?>(TypedResults.Problem(statusCode: StatusCodes.Status401Unauthorized))
            : next(context);
    }
}

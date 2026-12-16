using System.Globalization;
using System.Security.Claims;
using RSipe.App.Login;
using RSipe.Lib.Accounts;

namespace RSipe.App.Security;

/// <summary>Who is calling: the signed-in member's user id, from the claims a sign-in sets.</summary>
public static class Members
{
    /// <summary>Returns the caller's user id, or <see langword="null"/> when nobody is signed in.</summary>
    public static int? IdOf(ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;

    /// <summary>
    /// Returns the caller's user id, for an endpoint behind <see cref="RequireMemberFilter"/>, which
    /// lets only a signed-in member through.
    /// </summary>
    public static int Id(ClaimsPrincipal user) =>
        IdOf(user) ?? throw new InvalidOperationException("No signed-in member: put this endpoint behind RequireMemberFilter.");

    /// <summary>Returns the id of the caller's session, or <see langword="null"/>: only a sign-in with a code has one.</summary>
    public static int? SessionIdOf(ClaimsPrincipal user) =>
        int.TryParse(user.FindFirstValue(Sessions.SessionIdClaim), NumberStyles.None, CultureInfo.InvariantCulture, out var id) ? id : null;

    /// <summary>Returns <see langword="true"/> when the caller is an admin.</summary>
    public static bool IsAdmin(ClaimsPrincipal user) => user.IsInRole(nameof(UserRole.Admin));
}

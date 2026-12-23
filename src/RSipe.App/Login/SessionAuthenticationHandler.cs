using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;
using RSipe.App.Hosting;
using RSipe.DAL;

namespace RSipe.App.Login;

/// <summary>
/// Finds the signed-in member from the session token in the cookie, or in
/// <c>Authorization: Bearer</c> for a future native app. A session that is over
/// (<see cref="SessionAge"/>) is deleted. A use extends the time without use, with at most one write a day; it does not
/// move the maximum age.
/// </summary>
public sealed class SessionAuthenticationHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    RSipeDbContext database,
    TimeProvider clock)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    // A token is 43 characters; anything much longer is not one, and is not worth hashing.
    private const int TokenMax = 64;
    private const string BearerPrefix = "Bearer ";

    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        // The cookie has Path=/ (the __Host- prefix demands it), so the browser sends it with every
        // file too. Only the API needs a member, so only an API call looks the session up.
        if (!ApiPaths.IsApi(Request.Path))
            return AuthenticateResult.NoResult();

        var (token, fromCookie) = ReadToken();
        if (token is null)
            return AuthenticateResult.NoResult();
        if (token.Length > TokenMax)
            return AuthenticateResult.Fail("The session token is too long.");

        var cancellationToken = Context.RequestAborted;
        var hash = Secrets.Hash(token);
        var found = await database.Sessions
            .Where(session => session.TokenHash == hash)
            .Join(database.Users, session => session.UserId, user => user.Id, (session, user) => new
            {
                SessionId = session.Id,
                session.CreatedAt,
                session.LastUsedAt,
                UserId = user.Id,
                user.DisplayName,
                user.Role,
                user.LeftAt,
            })
            .FirstOrDefaultAsync(cancellationToken);
        if (found is null || found.LeftAt is not null)
            return AuthenticateResult.Fail("No such session.");

        var now = clock.GetUtcNow().UtcDateTime;
        if (SessionAge.HasEnded(found.CreatedAt, found.LastUsedAt, now))
        {
            await database.Sessions.Where(session => session.Id == found.SessionId).ExecuteDeleteAsync(cancellationToken);
            return AuthenticateResult.Fail("The session expired.");
        }

        if (now - found.LastUsedAt >= Sessions.WriteInterval)
        {
            await database.Sessions.Where(session => session.Id == found.SessionId)
                .ExecuteUpdateAsync(set => set.SetProperty(session => session.LastUsedAt, now), cancellationToken);
            await database.Users.Where(user => user.Id == found.UserId)
                .ExecuteUpdateAsync(set => set.SetProperty(user => user.LastActiveAt, now), cancellationToken);
            if (fromCookie)
            {
                Sessions.SetCookie(Response, token);
            }
        }

        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, found.UserId.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, found.DisplayName),
            new(ClaimTypes.Role, found.Role.ToString()),
            new(Sessions.SessionIdClaim, found.SessionId.ToString(CultureInfo.InvariantCulture)),
        ];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, Sessions.Scheme));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, Sessions.Scheme));
    }

    private (string? Token, bool FromCookie) ReadToken()
    {
        if (Request.Cookies.TryGetValue(Sessions.CookieName, out var cookie) && !string.IsNullOrEmpty(cookie))
            return (cookie, true);

        var authorization = Request.Headers[HeaderNames.Authorization].ToString();
        if (authorization.StartsWith(BearerPrefix, StringComparison.OrdinalIgnoreCase))
        {
            var bearer = authorization[BearerPrefix.Length..].Trim();
            if (bearer.Length > 0)
                return (bearer, false);
        }

        return (null, false);
    }
}

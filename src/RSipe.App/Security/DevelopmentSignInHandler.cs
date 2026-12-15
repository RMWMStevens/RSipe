using System.Globalization;
using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RSipe.DAL;
using RSipe.DAL.Entities;
using RSipe.Lib.Accounts;

namespace RSipe.App.Security;

/// <summary>
/// Signs in the synthetic user that the cookie <see cref="DevelopmentSignIn.CookieName"/> names,
/// and adds that user when it does not exist yet. Development and Testing only.
/// </summary>
/// <remarks>
/// Two first calls at the same time can both add the user. The lowest id always wins after that, so
/// every later call acts as the same user.
/// </remarks>
public sealed class DevelopmentSignInHandler(
    IOptionsMonitor<AuthenticationSchemeOptions> options,
    ILoggerFactory logger,
    UrlEncoder encoder,
    RSipeDbContext database)
    : AuthenticationHandler<AuthenticationSchemeOptions>(options, logger, encoder)
{
    protected override async Task<AuthenticateResult> HandleAuthenticateAsync()
    {
        if (!Request.Cookies.TryGetValue(DevelopmentSignIn.CookieName, out var cookie) || string.IsNullOrWhiteSpace(cookie))
            return AuthenticateResult.NoResult();

        var name = cookie.Trim();
        if (!SignInRules.IsValidName(name))
            return AuthenticateResult.Fail("The Development sign-in cookie holds no valid name.");

        var cancellationToken = Context.RequestAborted;
        var user = await database.Users.Where(u => u.DisplayName == name).OrderBy(u => u.Id).FirstOrDefaultAsync(cancellationToken);
        if (user is null)
        {
            user = new User { DisplayName = name };
            database.Users.Add(user);
            await database.SaveChangesAsync(cancellationToken);
        }

        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString(CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.DisplayName),
        ];
        // The stored role counts, as for a real session: a Development user whose row says Admin may use the admin pages.
        if (user.Role == UserRole.Admin)
        {
            claims = [.. claims, new Claim(ClaimTypes.Role, nameof(UserRole.Admin))];
        }
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, DevelopmentSignIn.Scheme));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, DevelopmentSignIn.Scheme));
    }
}

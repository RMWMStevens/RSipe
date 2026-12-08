using System.Security.Claims;
using System.Text.Encodings.Web;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using RSipe.DAL;
using RSipe.DAL.Entities;

namespace RSipe.App.Security;

/// <summary>
/// A sign-in for local runs and tests only: the cookie <see cref="CookieName"/> names a synthetic
/// user, and every call with it acts as that user. Only the Development and Testing environments
/// register it; on the server, which runs as Production, it does not exist and every member-only
/// call gets 401 until login ships.
/// </summary>
public static class DevelopmentSignIn
{
    public const string Scheme = "Development";
    public const string CookieName = "rsipe-dev-user";
    public const string SignInPath = "/api/v1/dev/sign-in";
    public const string SignOutPath = "/api/v1/dev/sign-out";
    public const string DefaultName = "Test cook";

    public static bool IsAvailable(IHostEnvironment environment)
    {
        ArgumentNullException.ThrowIfNull(environment);
        return environment.IsDevelopment() || environment.IsEnvironment("Testing");
    }

    /// <summary>
    /// Sets up authentication: with no scheme in Production, and with the Development sign-in as the
    /// only scheme in Development and Testing.
    /// </summary>
    public static IServiceCollection AddRSipeAuthentication(this IServiceCollection services, IHostEnvironment environment)
    {
        if (!IsAvailable(environment))
        {
            services.AddAuthentication();
            return services;
        }

        services.AddAuthentication(Scheme)
            .AddScheme<AuthenticationSchemeOptions, DevelopmentSignInHandler>(Scheme, configureOptions: null);
        return services;
    }

    /// <summary>
    /// In Development and Testing, maps <c>GET /api/v1/dev/sign-in?name=…</c>, which sets the cookie
    /// (default name "Test cook") and opens the app, and <c>GET /api/v1/dev/sign-out</c>.
    /// </summary>
    public static WebApplication MapDevelopmentSignIn(this WebApplication app)
    {
        ArgumentNullException.ThrowIfNull(app);
        if (!IsAvailable(app.Environment))
            return app;

        app.MapGet(SignInPath, (HttpContext context, string? name) =>
        {
            var displayName = string.IsNullOrWhiteSpace(name) ? DefaultName : name.Trim();
            if (!IsValidName(displayName))
                return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "The name must be 1 to 80 characters, on one line.");

            context.Response.Cookies.Append(CookieName, displayName, CookieOptions());
            return Results.Redirect("/app/");
        });

        app.MapGet(SignOutPath, (HttpContext context) =>
        {
            context.Response.Cookies.Delete(CookieName, CookieOptions());
            return Results.Redirect("/app/");
        });

        return app;
    }

    internal static bool IsValidName(string name) =>
        name.Length is > 0 and <= User.DisplayNameMax && !name.Any(char.IsControl);

    // Only API calls carry it. Strict, so another site can't make the browser send it.
    private static CookieOptions CookieOptions() => new()
    {
        Path = "/api",
        HttpOnly = true,
        SameSite = SameSiteMode.Strict,
        IsEssential = true,
    };
}

/// <summary>
/// Signs in the synthetic user that the cookie <see cref="DevelopmentSignIn.CookieName"/> names,
/// and adds that user when it does not exist yet.
/// </summary>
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
        if (!DevelopmentSignIn.IsValidName(name))
            return AuthenticateResult.Fail("The Development sign-in cookie holds no valid name.");

        var cancellationToken = Context.RequestAborted;
        var user = await database.Users.FirstOrDefaultAsync(u => u.DisplayName == name, cancellationToken);
        if (user is null)
        {
            user = new User { DisplayName = name };
            database.Users.Add(user);
            await database.SaveChangesAsync(cancellationToken);
        }

        Claim[] claims =
        [
            new(ClaimTypes.NameIdentifier, user.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new(ClaimTypes.Name, user.DisplayName),
        ];
        var principal = new ClaimsPrincipal(new ClaimsIdentity(claims, DevelopmentSignIn.Scheme));
        return AuthenticateResult.Success(new AuthenticationTicket(principal, DevelopmentSignIn.Scheme));
    }
}

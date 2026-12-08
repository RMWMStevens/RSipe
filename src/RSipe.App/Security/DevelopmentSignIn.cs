using Microsoft.AspNetCore.Authentication;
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

    public static bool IsAvailable(IHostEnvironment environment) =>
        environment.IsDevelopment() || environment.IsEnvironment("Testing");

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

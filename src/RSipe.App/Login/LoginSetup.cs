using Microsoft.AspNetCore.Authentication;
using RSipe.App.Security;
using RSipe.Lib.Mail;
using RSipe.Providers.Email;

namespace RSipe.App.Login;

/// <summary>
/// Sets up authentication, and the login when <c>Login:Enabled</c> is on.
/// </summary>
/// <remarks>
/// <list type="table">
/// <item><term>Production, login off</term><description>No scheme: every member-only call answers 401.</description></item>
/// <item><term>Development or Testing, login off</term><description>Only the Development sign-in.</description></item>
/// <item><term>Login on</term><description>The session scheme; in Development and Testing a call with the Development sign-in's cookie uses that one instead.</description></item>
/// </list>
/// </remarks>
public static class LoginSetup
{
    private const string ChooseScheme = "SessionOrDevelopment";

    public static bool IsEnabled(IConfiguration configuration) =>
        configuration.GetSection(LoginOptions.Section).GetValue<bool>(nameof(LoginOptions.Enabled));

    /// <summary>
    /// Registers authentication, and with the login on: its services, the background runner and a
    /// mail sender. Throws when the login is on outside Development and Testing without the mail
    /// settings, so the app does not start without a way to send codes.
    /// </summary>
    public static WebApplicationBuilder AddRSipeLogin(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        var local = DevelopmentSignIn.IsAvailable(builder.Environment);
        services.AddSingleton(TimeProvider.System);
        // Also with the login off: the public share page limits its requests with it.
        services.AddSingleton<RequestLimits>();

        if (!IsEnabled(builder.Configuration))
        {
            if (local)
                services.AddAuthentication(DevelopmentSignIn.Scheme).AddDevelopmentSignIn();
            else
                services.AddAuthentication();
            return builder;
        }

        services.Configure<LoginOptions>(builder.Configuration.GetSection(LoginOptions.Section));
        AddMailSender(builder, local);
        services.AddSingleton<MailBudget>();
        services.AddSingleton<BackgroundWork>();
        services.AddHostedService<BackgroundWorkService>();
        services.AddScoped<Sessions>();
        services.AddScoped<SignInOrchestrator>();
        services.AddScoped<AccountOrchestrator>();

        var authentication = services.AddAuthentication(local ? ChooseScheme : Sessions.Scheme)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(Sessions.Scheme, configureOptions: null);
        if (local)
        {
            authentication.AddDevelopmentSignIn().AddPolicyScheme(ChooseScheme, displayName: null, options =>
                options.ForwardDefaultSelector = context =>
                    context.Request.Cookies.ContainsKey(DevelopmentSignIn.CookieName) ? DevelopmentSignIn.Scheme : Sessions.Scheme);
        }

        return builder;
    }

    // SMTP when Mail:Host is set. Without it, Development and Testing write mails to the log, and
    // any other environment stops here with the settings it misses.
    private static void AddMailSender(WebApplicationBuilder builder, bool local)
    {
        var settings = builder.Configuration.GetSection(SmtpMailOptions.Section).Get<SmtpMailOptions>() ?? new SmtpMailOptions();
        if (local && string.IsNullOrWhiteSpace(settings.Host))
        {
            builder.Services.AddSingleton<IMailSender, DevelopmentMailSender>();
            return;
        }

        var missing = settings.Missing().ToList();
        if (missing.Count > 0)
        {
            throw new InvalidOperationException(
                $"Login:Enabled is on, but the mail setting {string.Join(", ", missing)} is missing. Set it, for " +
                "example as Mail__Password in /etc/rsipe-com/app.env, or switch Login:Enabled off.");
        }

        builder.Services.AddSmtpMail(builder.Configuration);
    }
}

using Microsoft.AspNetCore.Authentication;
using RSipe.App.JoinRequests;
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
    /// mail sender. When the login is on outside Development and Testing without the mail settings,
    /// the host refuses to start, so the app does not run without a way to send codes.
    /// </summary>
    public static WebApplicationBuilder AddRSipeLogin(this WebApplicationBuilder builder)
    {
        var services = builder.Services;
        // A published build holds none of the Development tools (RSipe.App.csproj), so there it is never local.
        var local = false;
#if DEVELOPMENT_TOOLS
        local = DevelopmentSignIn.IsAvailable(builder.Environment);
#endif

        if (!IsEnabled(builder.Configuration))
        {
#if DEVELOPMENT_TOOLS
            if (local)
            {
                services.AddAuthentication(DevelopmentSignIn.Scheme).AddDevelopmentSignIn();
                return builder;
            }
#endif
            services.AddAuthentication();
            return builder;
        }

        services.Configure<LoginOptions>(builder.Configuration.GetSection(LoginOptions.Section));
        AddMailSender(builder, local);
        services.AddSingleton<MailBudget>();
        services.AddSingleton<FailedCodeMails>();
        services.AddSingleton<BackgroundWork>();
        services.AddHostedService<BackgroundWorkService>();
        services.AddHostedService<AdminRoleSync>();
        services.AddScoped<Sessions>();
        services.AddScoped<SignInOrchestrator>();
        services.AddScoped<AccountOrchestrator>();
        services.AddJoinRequests();

        var authentication = services.AddAuthentication(local ? ChooseScheme : Sessions.Scheme)
            .AddScheme<AuthenticationSchemeOptions, SessionAuthenticationHandler>(Sessions.Scheme, configureOptions: null);
#if DEVELOPMENT_TOOLS
        if (local)
        {
            authentication.AddDevelopmentSignIn().AddPolicyScheme(ChooseScheme, displayName: null, options =>
                options.ForwardDefaultSelector = context =>
                    context.Request.Cookies.ContainsKey(DevelopmentSignIn.CookieName) ? DevelopmentSignIn.Scheme : Sessions.Scheme);
        }
#endif

        return builder;
    }

    // SMTP when Mail:Host is set. Without it, Development and Testing write mails to the log, and
    // any other environment stops at start with the settings it misses. The check runs when the host
    // starts, not while it is built: the migration bundle builds the app without starting it, and
    // runs without the mail settings.
    private static void AddMailSender(WebApplicationBuilder builder, bool local)
    {
        var settings = builder.Configuration.GetSection(SmtpMailOptions.Section).Get<SmtpMailOptions>() ?? new SmtpMailOptions();
#if DEVELOPMENT_TOOLS
        if (local && string.IsNullOrWhiteSpace(settings.Host))
        {
            builder.Services.AddSingleton<IMailSender, DevelopmentMailSender>();
            return;
        }
#endif

        var missing = settings.Missing().ToList();
        if (missing.Count > 0)
        {
            var names = string.Join(", ", missing);
            var message = (missing.Count == 1 ? $"Login:Enabled is on, but the mail setting {names} is missing. Set it" : $"Login:Enabled is on, but the mail settings {names} are missing. Set them") +
                ", for example as Mail__Password in /etc/rsipe-com/app.env, or switch Login:Enabled off.";
            builder.Services.AddHostedService(_ => new MissingMailSettings(message));
            return;
        }

        builder.Services.AddSmtpMail(builder.Configuration);
    }

    /// <summary>Stops the host at start with the message about the missing mail settings.</summary>
    private sealed class MissingMailSettings(string message) : IHostedService
    {
        public Task StartAsync(CancellationToken cancellationToken) => throw new InvalidOperationException(message);

        public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
    }
}

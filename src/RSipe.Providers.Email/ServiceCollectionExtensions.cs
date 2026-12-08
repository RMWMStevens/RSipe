using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RSipe.Lib.Mail;

namespace RSipe.Providers.Email;

public static class ServiceCollectionExtensions
{
    /// <summary>Registers <see cref="SmtpMailSender"/> as the <see cref="IMailSender"/>, with the settings under <c>Mail</c>.</summary>
    public static IServiceCollection AddSmtpMail(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<SmtpMailOptions>(configuration.GetSection(SmtpMailOptions.Section));
        return services.AddSingleton<IMailSender, SmtpMailSender>();
    }
}

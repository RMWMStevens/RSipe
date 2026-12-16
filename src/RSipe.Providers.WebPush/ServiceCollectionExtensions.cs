using Microsoft.Extensions.DependencyInjection;
using RSipe.Lib.Push;

namespace RSipe.Providers.WebPush;

public static class ServiceCollectionExtensions
{
    private static readonly TimeSpan CallTimeout = TimeSpan.FromSeconds(10);

    /// <summary>
    /// Registers <see cref="WebPushSender"/> as the <see cref="IPushSender"/>. Its HTTP client follows no redirect,
    /// keeps no cookie, uses no proxy and sends no trace id.
    /// </summary>
    public static IServiceCollection AddWebPush(this IServiceCollection services)
    {
        services.AddHttpClient<IPushSender, WebPushSender>(client => client.Timeout = CallTimeout)
            // The factory's own logging writes the request address, and whoever has it can send to that device.
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                UseProxy = false,
                ActivityHeadersPropagator = null,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            });
        return services;
    }
}

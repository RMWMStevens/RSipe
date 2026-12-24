using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RSipe.Lib.Offers;

namespace RSipe.Providers.PrijsProfeet;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="PrijsProfeetSource"/> as the <see cref="IOfferSource"/> and <see cref="CommonsLogoSource"/>
    /// as the <see cref="ILogoSource"/>, with the settings under <c>PrijsProfeet</c>. The offer client follows no
    /// redirect and keeps no cookie; the logo client follows redirects, and its source checks where they end.
    /// Both name RSipe in their User-Agent and set their own time limit per call.
    /// </summary>
    public static IServiceCollection AddPrijsProfeet(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<PrijsProfeetOptions>(configuration.GetSection(PrijsProfeetOptions.Section));
        services.AddHttpClient<IOfferSource, PrijsProfeetSource>(client =>
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd(PrijsProfeetOptions.UserAgent);
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                UseProxy = false,
                ActivityHeadersPropagator = null,
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            });
        services.AddHttpClient<ILogoSource, CommonsLogoSource>(client =>
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd(PrijsProfeetOptions.UserAgent);
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = true,
                UseCookies = false,
                UseProxy = false,
                ActivityHeadersPropagator = null,
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            });
        return services;
    }
}

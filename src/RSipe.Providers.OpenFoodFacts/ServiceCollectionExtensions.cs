using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using RSipe.Lib.Products;

namespace RSipe.Providers.OpenFoodFacts;

public static class ServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="OpenFoodFactsSource"/> as the <see cref="IProductSource"/>, with the settings under <c>OpenFoodFacts</c>.
    /// The HTTP client follows no redirect, keeps no cookie, uses no proxy, sends no trace id and names RSipe in its User-Agent.
    /// </summary>
    public static IServiceCollection AddOpenFoodFacts(this IServiceCollection services, IConfiguration configuration)
    {
        services.Configure<OpenFoodFactsOptions>(configuration.GetSection(OpenFoodFactsOptions.Section));
        services.AddHttpClient<IProductSource, OpenFoodFactsSource>(client =>
            {
                client.DefaultRequestHeaders.UserAgent.ParseAdd(OpenFoodFactsOptions.UserAgent);
                // The source sets its own time limit per call.
                client.Timeout = Timeout.InfiniteTimeSpan;
            })
            // The factory's own logging writes the request address, which holds the barcode: what a member scans says what they cook.
            .RemoveAllLoggers()
            .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
            {
                AllowAutoRedirect = false,
                UseCookies = false,
                UseProxy = false,
                // No traceparent header: Open Food Facts gets no trace id of the app.
                ActivityHeadersPropagator = null,
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                PooledConnectionLifetime = TimeSpan.FromMinutes(2),
            });
        return services;
    }
}

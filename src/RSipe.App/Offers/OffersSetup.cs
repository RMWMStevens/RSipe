using Microsoft.Data.Sqlite;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using RSipe.Providers.PrijsProfeet;

namespace RSipe.App.Offers;

public static class OffersSetup
{
    /// <summary>
    /// Registers the offers: the source, the snapshot file and the logo files in the data folder, the fetch service
    /// and the orchestrator. The folder is the <c>Offers:Folder</c> setting, else <c>offers</c> next to the database
    /// file: inside the data folder on the server, so the app's sandbox needs no change. Development sets the setting
    /// to <c>offers.dev</c>, which git ignores, so a local run puts no offer data in the repo. While
    /// <c>Offers:Enabled</c> is off, the fetch service does nothing and every route answers 404.
    /// </summary>
    public static WebApplicationBuilder AddRSipeOffers(this WebApplicationBuilder builder, string connectionString)
    {
        var folder = builder.Configuration.GetSection(OffersOptions.Section)["Folder"];
        if (string.IsNullOrWhiteSpace(folder))
        {
            var dataSource = new SqliteConnectionStringBuilder(connectionString).DataSource;
            folder = Path.Combine(Path.GetDirectoryName(Path.GetFullPath(dataSource))!, "offers");
        }

        var full = Path.GetFullPath(folder);
        builder.Services.Configure<OffersOptions>(builder.Configuration.GetSection(OffersOptions.Section));
        builder.Services.AddPrijsProfeet(builder.Configuration);
        builder.Services.AddSingleton(serviceProvider =>
            new OfferSnapshot(Path.Combine(full, "offers.json"), serviceProvider.GetRequiredService<ILogger<OfferSnapshot>>()));
        builder.Services.AddSingleton(serviceProvider =>
            new LogoFiles(full, serviceProvider.GetRequiredService<ILogger<LogoFiles>>()));
        builder.Services.AddScoped<OffersOrchestrator>();
        builder.Services.AddScoped<OfferSavings>();
        builder.Services.AddSingleton<OffersFetchService>();
        builder.Services.AddHostedService(HostedFetchService);
        return builder;
    }

    /// <summary>The fetch service as the host's background work. Named, so a test host can tell this registration
    /// apart and keep the timed loop out of its way, as it does for the translation sweep.</summary>
    internal static OffersFetchService HostedFetchService(IServiceProvider services) => services.GetRequiredService<OffersFetchService>();
}

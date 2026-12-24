using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using RSipe.App.Offers;
using RSipe.App.Photos;
using RSipe.App.Security;
using RSipe.App.Translations;
using RSipe.DAL;
using RSipe.Lib.Import;
using RSipe.Lib.Mail;
using RSipe.Lib.Offers;
using RSipe.Lib.Products;
using RSipe.Lib.Push;
using RSipe.Lib.Translation;

namespace RSipe.App.Tests.Support;

/// <summary>
/// Runs the real app in memory, on its own in-memory SQLite database, so a test run writes no database
/// file. Every factory keeps a copy of every log line (<c>Logs</c>). With <see cref="LoginEnabled"/>, the
/// login is on, with a test clock and a fake mail sender.
/// </summary>
public sealed class AppFactory : WebApplicationFactory<Program>
{
    public const string AdminEmail = "admin@example.com";
    public const string AdminName = "Admin";

    // Never closed: the database lives in this connection, until the test process ends.
    private static readonly Lazy<SqliteConnection> MigratedDatabase = new(() =>
    {
        var connection = new SqliteConnection("Data Source=:memory:");
        connection.Open();
        using var database = new RSipeDbContext(new DbContextOptionsBuilder<RSipeDbContext>().UseSqlite(connection).Options);
        database.Database.Migrate();
        return connection;
    });

    private readonly SqliteConnection _keeper;

    public AppFactory()
    {
        var memoryDatabase = $"Data Source=rsipe-test-{Guid.NewGuid():N};Mode=Memory;Cache=Shared;Pooling=False";
        // An in-memory database lives only while a connection to it is open. This one stays open
        // until the factory is disposed, so the database outlives the connections of the app.
        _keeper = new SqliteConnection(memoryDatabase);
        _keeper.Open();
        ConnectionString = memoryDatabase;
        PhotoFolder = Path.Combine(Path.GetTempPath(), $"rsipe-test-photos-{Guid.NewGuid():N}");
        OffersFolder = Path.Combine(Path.GetTempPath(), $"rsipe-test-offers-{Guid.NewGuid():N}");
    }

    /// <summary>The folder for the app's photo files. Every factory has its own, so a test sees only its own photos.</summary>
    public string PhotoFolder { get; }

    /// <summary>The folder for the offers snapshot and logo files. Every factory has its own; a restart test shares one.</summary>
    public string OffersFolder { get; init; }

    /// <summary>The app's connection string. The default is the factory's in-memory database; a test that needs a file sets its own.</summary>
    public string ConnectionString { get; init; }

    public string EnvironmentName { get; init; } = "Testing";

    /// <summary>Switches the login on, with <see cref="AdminEmail"/> as the admin setting.</summary>
    public bool LoginEnabled { get; init; }

    /// <summary>A translation service for the app to use, such as <see cref="FakeTranslator"/>. Without one the app translates nothing.</summary>
    public ITranslator? Translator { get; init; }

    /// <summary>The translation check for the app to use, such as the real <see cref="TranslationCheck"/>. Without one a no-op is used.</summary>
    public ITranslationCheck? Check { get; init; }

    /// <summary>A recipe reader for the app to use, such as <see cref="FakeRecipeReader"/>. Without one the app has none, as with no <c>Mistral__ApiKey</c>.</summary>
    public IRecipeReader? RecipeReader { get; init; }

    /// <summary>A product source for the app to use, such as <see cref="FakeProductSource"/>. Without one a product call throws, so no test reaches the real Open Food Facts by mistake.</summary>
    public IProductSource? ProductSource { get; init; }

    /// <summary>An offer source for the app to use, such as <see cref="FakeOfferSource"/>. Without one an offer call throws, so no test reaches the real PrijsProfeet by mistake.</summary>
    public IOfferSource? OfferSource { get; init; }

    /// <summary>A logo source for the app to use. Without one a logo call throws, so no test reaches the real Wikimedia Commons by mistake.</summary>
    public ILogoSource? LogoSource { get; init; }

    /// <summary>The logos the offers keep, with the hash of the test's own bytes. Without one the app's own list is used, whose hashes no test bytes match.</summary>
    public IReadOnlyList<LogoFiles.Logo>? OfferLogos { get; init; }

    /// <summary>More settings, as <c>Section:Key</c>.</summary>
    public IReadOnlyDictionary<string, string?> Settings { get; init; } = new Dictionary<string, string?>();

    /// <summary>The mail settings that Production needs to start, as the server's <c>app.env</c> gives them.</summary>
    public static IReadOnlyDictionary<string, string?> ProductionMailSettings { get; } = new Dictionary<string, string?>
    {
        ["Mail:Host"] = "smtp.example.com",
        ["Mail:User"] = "rsipe@example.com",
        ["Mail:Password"] = "not-a-real-password",
        ["Mail:From"] = "rsipe@example.com",
    };

    public TestClock Clock { get; } = new();

    public FakeMailSender Mail { get; } = new();

    public LogCapture Logs { get; } = new();

    /// <summary>The push sender of every factory, so no test reaches a real push service.</summary>
    public FakePushSender Push { get; } = new();

    /// <summary>The free space the app sees on the photo disk.</summary>
    public long FreeBytes { get; set; } = long.MaxValue;

    /// <summary>
    /// Fills the app's empty database with a copy of one that has every migration applied, so the migrations
    /// run once per test run, then starts the app: at start it reads the database, as after the server's
    /// migration bundle. To run migrations on a database that has tables, call EF's <c>MigrateAsync</c>:
    /// this copy would replace everything in it, so it throws.
    /// </summary>
    public async Task MigrateDatabaseAsync(CancellationToken cancellationToken)
    {
        await using var database = new SqliteConnection(ConnectionString);
        await database.OpenAsync(cancellationToken);
        await using var tables = database.CreateCommand();
        tables.CommandText = "SELECT COUNT(*) FROM sqlite_master";
        if ((long)(await tables.ExecuteScalarAsync(cancellationToken))! > 0)
            throw new InvalidOperationException("The database has tables already. Call database.Database.MigrateAsync instead.");

        var migrated = MigratedDatabase.Value;
        // All tests share this one connection, and a connection takes one call at a time.
        lock (migrated)
        {
            migrated.BackupDatabase(database);
        }

        _ = Services;
    }

    /// <summary>Runs <paramref name="work"/> on a database context of its own.</summary>
    public async Task<T> WithDatabaseAsync<T>(Func<RSipeDbContext, Task<T>> work)
    {
        await using var scope = Services.CreateAsyncScope();
        return await work(scope.ServiceProvider.GetRequiredService<RSipeDbContext>());
    }

    /// <summary>
    /// Returns a database context on the factory's database that the caller owns and disposes, with the
    /// interceptors added, such as <see cref="BeforeSave"/>.
    /// </summary>
    public RSipeDbContext NewContext(params IInterceptor[] interceptors) =>
        new(new DbContextOptionsBuilder<RSipeDbContext>().UseSqlite(ConnectionString).AddInterceptors(interceptors).Options);

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();
        _keeper.Dispose();

        if (Directory.Exists(PhotoFolder))
        {
            Directory.Delete(PhotoFolder, recursive: true);
        }

        if (Directory.Exists(OffersFolder))
        {
            Directory.Delete(OffersFolder, recursive: true);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting("ConnectionStrings:RSipe", ConnectionString);
        builder.UseSetting("Photos:Folder", PhotoFolder);
        builder.UseSetting("Offers:Folder", OffersFolder);
        foreach (var (key, value) in Settings)
        {
            builder.UseSetting(key, value);
        }

        // Outside Development the host only sees its own wwwroot. This adds the client's files
        // from its build output, as a publish puts them under wwwroot/app.
        builder.UseStaticWebAssets();
        builder.ConfigureTestServices(services => services.AddSingleton<ILoggerProvider>(Logs));
        if (Translator is not null)
        {
            // The tests run the sweep themselves, so the timed one stays out of their way.
            builder.ConfigureTestServices(services =>
            {
                services.AddSingleton(Translator);
                foreach (var hosted in services.Where(d => d.ImplementationType == typeof(TranslationSweepService)).ToList())
                {
                    services.Remove(hosted);
                }
            });
        }

        if (RecipeReader is not null)
        {
            builder.ConfigureTestServices(services => services.AddSingleton(RecipeReader));
        }

        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<FreeSpace>();
            services.AddSingleton<FreeSpace>(() => FreeBytes);
            services.RemoveAll<IProductSource>();
            services.AddSingleton(ProductSource ?? new NoNetworkProductSource());
            services.RemoveAll<IOfferSource>();
            services.AddSingleton(OfferSource ?? new NoNetworkOfferSource());
            services.RemoveAll<ILogoSource>();
            services.AddSingleton(LogoSource ?? new NoNetworkLogoSource());
            if (OfferLogos is not null)
            {
                services.RemoveAll<LogoFiles>();
                services.AddSingleton(serviceProvider =>
                    new LogoFiles(OffersFolder, serviceProvider.GetRequiredService<ILogger<LogoFiles>>(), OfferLogos));
            }
            services.RemoveAll<IPushSender>();
            services.AddSingleton<IPushSender>(Push);
            services.AddSingleton(Check ?? new NoOpTranslationCheck());

            // The tests drive the offer fetch themselves, so its timed loop stays out of their way: the waits run
            // on the test clock, and a clock a test moves must not start a run. Same idea as the translation sweep above.
            foreach (var hosted in services.Where(descriptor => descriptor.ImplementationFactory?.Method.Name == nameof(OffersSetup.HostedFetchService)).ToList())
            {
                services.Remove(hosted);
            }
        });

        if (!LoginEnabled)
            return;

        builder.UseSetting("Login:Enabled", "true");
        builder.UseSetting("Login:AdminEmail", AdminEmail);
        builder.UseSetting("Login:AdminName", AdminName);
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(Clock);
            services.RemoveAll<IMailSender>();
            services.AddSingleton<IMailSender>(Mail);
            services.AddSingleton<IStartupFilter, TestClientAddress>();
        });
    }
}

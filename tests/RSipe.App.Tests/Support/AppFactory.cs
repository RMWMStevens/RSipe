using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using RSipe.App.Security;
using RSipe.DAL;

namespace RSipe.App.Tests.Support;

/// <summary>
/// Runs the real app in memory, on its own temporary SQLite file, and deletes that file afterwards.
/// </summary>
public sealed class AppFactory : WebApplicationFactory<Program>
{
    private static readonly string[] DatabaseFileSuffixes = ["", "-journal", "-shm", "-wal"];

    public AppFactory()
    {
        DatabasePath = Path.Combine(Path.GetTempPath(), $"rsipe-test-{Guid.NewGuid():N}.db");
        // No pooling, so no open connection keeps the file locked when the test deletes it.
        ConnectionString = $"Data Source={DatabasePath};Pooling=False";
    }

    public string DatabasePath { get; }

    public string ConnectionString { get; init; }

    public string EnvironmentName { get; init; } = "Testing";

    /// <summary>
    /// Returns a client that is signed in as the synthetic user <paramref name="displayName"/>,
    /// through the Development sign-in's cookie. The user is added at its first call.
    /// </summary>
    public HttpClient CreateClientFor(string displayName)
    {
        var client = CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false });
        client.DefaultRequestHeaders.Add("Cookie", $"{DevelopmentSignIn.CookieName}={Uri.EscapeDataString(displayName)}");
        return client;
    }

    public async Task MigrateDatabaseAsync(CancellationToken cancellationToken)
    {
        await using var scope = Services.CreateAsyncScope();
        var database = scope.ServiceProvider.GetRequiredService<RSipeDbContext>();
        await database.Database.MigrateAsync(cancellationToken);
    }

    public override async ValueTask DisposeAsync()
    {
        await base.DisposeAsync();

        foreach (var suffix in DatabaseFileSuffixes)
        {
            File.Delete(DatabasePath + suffix);
        }
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(EnvironmentName);
        builder.UseSetting("ConnectionStrings:RSipe", ConnectionString);
        // Outside Development the host only sees its own wwwroot. This adds the client's files
        // from its build output, as a publish puts them under wwwroot/app.
        builder.UseStaticWebAssets();
    }
}

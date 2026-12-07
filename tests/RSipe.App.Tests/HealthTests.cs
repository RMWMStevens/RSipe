using System.Text.Json;
using RSipe.App.Health;
using RSipe.App.Tests.Support;
using RSipe.Lib.Health;
using RSipe.Lib.Versioning;

namespace RSipe.App.Tests;

public sealed class HealthTests
{
    private static CancellationToken Token => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Health_DatabaseMigrated_Returns200WithVersion()
    {
        await using var factory = new AppFactory();
        await factory.MigrateDatabaseAsync(Token);

        var response = await factory.CreateClient().GetAsync(new Uri(HealthResponse.Path, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("application/json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal("ok", body.GetProperty("status").GetString());
        Assert.Equal(AppVersion.Of(typeof(HealthEndpoints).Assembly), body.GetProperty("version").GetString());
    }

    [Fact]
    public async Task Health_DatabaseFileMissing_Returns503()
    {
        var missingFolder = Path.Combine(Path.GetTempPath(), $"rsipe-test-missing-{Guid.NewGuid():N}");
        await using var factory = new AppFactory
        {
            ConnectionString = $"Data Source={Path.Combine(missingFolder, "rsipe.db")};Pooling=False",
        };

        var response = await factory.CreateClient().GetAsync(new Uri(HealthResponse.Path, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal("unavailable", body.GetProperty("status").GetString());
        Assert.False(Directory.Exists(missingFolder));
    }

    [Fact]
    public async Task Health_FileIsNotDatabase_Returns503()
    {
        await using var factory = new AppFactory();
        await File.WriteAllTextAsync(factory.DatabasePath, "not a database", Token);

        var response = await factory.CreateClient().GetAsync(new Uri(HealthResponse.Path, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal("unavailable", body.GetProperty("status").GetString());
    }

    [Fact]
    public async Task Health_MigrationPending_Returns503()
    {
        await using var factory = new AppFactory();
        await File.WriteAllBytesAsync(factory.DatabasePath, [], Token);

        var response = await factory.CreateClient().GetAsync(new Uri(HealthResponse.Path, UriKind.Relative), Token);

        Assert.Equal(HttpStatusCode.ServiceUnavailable, response.StatusCode);
        var body = await response.Content.ReadFromJsonAsync<JsonElement>(Token);
        Assert.Equal("unavailable", body.GetProperty("status").GetString());
    }

    [Fact]
    public void Startup_WithoutConnectionString_StopsWithMessageThatNamesSetting()
    {
        using var factory = new AppFactory { ConnectionString = string.Empty };

        var exception = Assert.ThrowsAny<Exception>(factory.CreateClient);

        Assert.Contains("ConnectionStrings:RSipe", exception.GetBaseException().Message, StringComparison.Ordinal);
    }
}

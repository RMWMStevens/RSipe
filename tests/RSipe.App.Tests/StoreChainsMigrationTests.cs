using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The store chains migration only adds one column with a default, so the release before it runs on the new schema
/// (docs/migrations.md, rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class StoreChainsMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_GivesEveryMemberNoChains_AndTheOldInsertStillWorks()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddStoreChains", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);

            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);

            await migrator.MigrateAsync(target, Token);

            // The release before this one names no StoreChains column.
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (8, 'Bas', 0, 0)", Token);

            Assert.Equal(["Mia 0", "Bas 0"], await database.Database.SqlQueryRaw<string>("SELECT DisplayName || ' ' || StoreChains AS \"Value\" FROM Users WHERE Id IN (7, 8) ORDER BY Id").ToListAsync(Token));
            return 0;
        });
    }
}

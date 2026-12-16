using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The shopping days migration only adds two columns with a default, so the release before it runs on the new schema
/// (docs/migrations.md, rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class ShoppingDaysMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_GivesEveryGroupAndMemberNoDays_AndTheOldInsertStillWorks()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddShoppingDays", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);

            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Groups (Id, Name, CreatedAt) VALUES (1, 'Home', '2026-12-01')", Token);

            await migrator.MigrateAsync(target, Token);

            // The release before this one names no ShoppingDays column.
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (8, 'Bas', 0, 0)", Token);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Groups (Id, Name, CreatedAt) VALUES (2, 'Work', '2026-12-02')", Token);

            Assert.Equal(["Mia 0", "Bas 0"], await database.Database.SqlQueryRaw<string>("SELECT DisplayName || ' ' || ShoppingDays AS \"Value\" FROM Users WHERE Id IN (7, 8) ORDER BY Id").ToListAsync(Token));
            Assert.Equal(["Home 0", "Work 0"], await database.Database.SqlQueryRaw<string>("SELECT Name || ' ' || ShoppingDays AS \"Value\" FROM Groups ORDER BY Id").ToListAsync(Token));
            return 0;
        });
    }
}

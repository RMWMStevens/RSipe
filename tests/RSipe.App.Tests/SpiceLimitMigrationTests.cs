using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The spice limit migration only adds: a nullable column on the users and one on the groups, so the release before it
/// runs on the new schema (docs/migrations.md, rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class SpiceLimitMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_AddsOnlyTheTwoColumns_KeepsTheData_AndTheReleaseBeforeStillWrites()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddSpiceLimit", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await MigrationSchema.SchemaAsync(database);

            // What the release before writes: no spice limit column.
            const string User = "INSERT INTO Users (Id, DisplayName, Role, MailLanguage, Diet) VALUES ({0}, 'Mia', 0, 0, 1)";
            const string Group = "INSERT INTO Groups (Id, Name, CreatedAt, ShoppingDays) VALUES ({0}, 'Home', '2026-12-01', 0)";
            await database.Database.ExecuteSqlRawAsync(User, [7], Token);
            await database.Database.ExecuteSqlRawAsync(Group, [3], Token);

            await migrator.MigrateAsync(target, Token);
            await database.Database.ExecuteSqlRawAsync(User, [8], Token);
            await database.Database.ExecuteSqlRawAsync(Group, [4], Token);

            var after = await MigrationSchema.SchemaAsync(database);
            Assert.Equal(before.Keys.Order(StringComparer.Ordinal), after.Keys.Order(StringComparer.Ordinal));
            Assert.Equal(["Groups", "Users"], after.Keys.Where(table => after[table] != before[table]).Order(StringComparer.Ordinal));
            Assert.Contains(";SpiceMax:INTEGER:0::0", after["Users"], StringComparison.Ordinal);
            Assert.Contains(";SpiceMax:INTEGER:0::0", after["Groups"], StringComparison.Ordinal);
            Assert.Equal(2, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Users WHERE Diet = 1 AND SpiceMax IS NULL").SingleAsync(Token));
            Assert.Equal(2, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Groups WHERE Name = 'Home' AND SpiceMax IS NULL").SingleAsync(Token));
            return 0;
        });
    }
}

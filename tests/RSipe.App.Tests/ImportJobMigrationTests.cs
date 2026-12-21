using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The import jobs migration only adds one table, so the release before it runs on the new schema
/// (docs/migrations.md, rule 1), and a database with data keeps all of it.
/// </summary>
public sealed class ImportJobMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_AddsTheImportJobsTable_AndKeepsTheDataOfAFilledDatabase()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddImportJobs", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await MigrationSchema.SchemaAsync(database);
            Assert.DoesNotContain("ImportJobs", before.Keys);
            await database.Database.ExecuteSqlRawAsync("INSERT INTO Users (Id, DisplayName, Role, MailLanguage) VALUES (7, 'Mia', 0, 0)", Token);

            await migrator.MigrateAsync(target, Token);
            var after = await MigrationSchema.SchemaAsync(database);

            foreach (var (table, columns) in before.Where(pair => pair.Key != "__EFMigrationsHistory"))
            {
                Assert.Equal(columns, after[table]);
            }
            Assert.Equal(["ImportJobs"], after.Keys.Except(before.Keys));
            Assert.Equal(0, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM ImportJobs").SingleAsync(Token));
            Assert.Equal(1, await database.Database.SqlQueryRaw<int>("SELECT COUNT(*) AS \"Value\" FROM Users WHERE Id = 7 AND DisplayName = 'Mia'").SingleAsync(Token));
            return 0;
        });
    }
}

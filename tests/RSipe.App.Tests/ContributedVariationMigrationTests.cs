using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The contributed variations migration only adds tables, so the release before it runs on the new schema
/// (docs/migrations.md, rule 1).
/// </summary>
public sealed class ContributedVariationMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_ChangesNoExistingTableAndAddsTheContributedVariationTables()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            // From the migration right before ours to ours: a migration of another feature, before or after, is not part of it.
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddContributedVariations", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await VariationMigrationTests.SchemaAsync(database);
            Assert.DoesNotContain("ContributedVariations", before.Keys);

            await migrator.MigrateAsync(target, Token);
            var after = await VariationMigrationTests.SchemaAsync(database);

            foreach (var (table, columns) in before.Where(pair => pair.Key != "__EFMigrationsHistory"))
            {
                Assert.Equal(columns, after[table]);
            }
            Assert.Equal(
                ["ContributedVariationChanges", "ContributedVariationSteps", "ContributedVariations"],
                after.Keys.Except(before.Keys).Order(StringComparer.Ordinal));
            return 0;
        });
    }
}

using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using RSipe.App.Tests.Support;

namespace RSipe.App.Tests;

/// <summary>
/// The variations migration only adds tables, so the release before it runs on the new schema
/// (docs/migrations.md, rule 1).
/// </summary>
public sealed class VariationMigrationTests : IAsyncLifetime
{
    private readonly AppFactory _factory = new();

    private static CancellationToken Token => TestContext.Current.CancellationToken;

    public ValueTask InitializeAsync() => ValueTask.CompletedTask;

    public async ValueTask DisposeAsync() => await _factory.DisposeAsync();

    [Fact]
    public async Task Migration_ChangesNoExistingTableAndAddsTheVariationTables()
    {
        await _factory.WithDatabaseAsync(async database =>
        {
            // From the migration right before ours to ours: a migration of another feature, before or after, is not part of it.
            var migrations = database.Database.GetMigrations().ToList();
            var target = migrations.Single(name => name.EndsWith("_AddVariations", StringComparison.Ordinal));
            var migrator = database.GetService<IMigrator>();
            await migrator.MigrateAsync(migrations[migrations.IndexOf(target) - 1], Token);
            var before = await MigrationSchema.SchemaAsync(database);
            Assert.DoesNotContain("Variations", before.Keys);

            await migrator.MigrateAsync(target, Token);
            var after = await MigrationSchema.SchemaAsync(database);

            foreach (var (table, columns) in before.Where(pair => pair.Key != "__EFMigrationsHistory"))
            {
                Assert.Equal(columns, after[table]);
            }
            Assert.Equal(
                ["VariationChanges", "VariationSteps", "Variations"],
                after.Keys.Except(before.Keys).Order(StringComparer.Ordinal));
            return 0;
        });
    }
}
